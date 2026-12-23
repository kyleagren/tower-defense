using Godot;
using System.Collections.Generic;

public partial class Enemy : CharacterBody3D, IDamageable
{
    [Export] public CollisionShape3D BodyCollision { get; private set; }
    [Export] public CollisionShape3D HeadCollision { get; private set; }
    [Export] public MeshInstance3D HeadWeakPoint { get; private set; }
    [Export] public MeshInstance3D BodyWeakPoint { get; private set; }
    [Export] public MeshInstance3D ArmLWeakPoint { get; private set; }
    [Export] public MeshInstance3D ArmRWeakPoint { get; private set; }
    [Export] public MeshInstance3D LegLWeakPoint { get; private set; }
    [Export] public MeshInstance3D LegRWeakPoint { get; private set; }
    [Export] public Node3D ShoulderAttachment { get; private set; }
    [Export] public float RagdollCleanupDelay = 2f;
    [Export] public float MaxHealth = 200f;
    [Export] public float CenterMassHeight = 1f;
    // Kilograms. Knockback divides by it, so a heavy enemy moves less but is never made immune.
    [Export] public float Mass = 80f;
    [Export] public int ManaReward = 2;
    [Export] public int GoldReward = 1;
    [Export] public float DropChance = 0.15f;
    [Export] public int LootRolls = 1;
    [Export] public HealthBar3D HealthBar { get; private set; }
    [Export] public PackedScene FloatingTextScene { get; private set; }

    private static readonly Material _blisterBubbleMaterial = GD.Load<Material>("res://enemies/visual_effects/blister_bubble.tres");
    private static readonly PackedScene _blisterPopScene = GD.Load<PackedScene>("res://enemies/death_effects/blister_pop.tscn");
    private const int BlisterBubbleCount = 4;
    // Of the body capsule's radius.
    private const float BlisterBubbleSize = 0.35f;
    private const float BlisterPulseSpeed = 3f;
    private const float BlisterPulseAmount = 0.2f;

    private readonly List<MeshInstance3D> _blisterBubbles = new();

    private static readonly Material _wetBody = GD.Load<Material>("res://enemies/visual_effects/wet_body.tres");
    private static readonly Material _frostBody = GD.Load<Material>("res://enemies/visual_effects/frost_body.tres");
    private static readonly PackedScene _shockArcsScene = GD.Load<PackedScene>("res://enemies/visual_effects/shock_arcs.tscn");
    private static readonly PackedScene _drenchedDripsScene = GD.Load<PackedScene>("res://enemies/visual_effects/drenched_drips.tscn");
    private static readonly PackedScene _chillMistScene = GD.Load<PackedScene>("res://enemies/visual_effects/chill_mist.tscn");

    private ShockArcs _shockArcs;
    private GpuParticles3D _drenchedDrips;
    private GpuParticles3D _chillMist;

    // Burning: a glow over the body and flames up a shell around it. Immolation burns hotter.
    private static readonly Material _burningGlow = GD.Load<Material>("res://enemies/visual_effects/burning_glow.tres");
    private static readonly Material _immolationGlow = GD.Load<Material>("res://enemies/visual_effects/burning_glow_hot.tres");
    private static readonly Material _burningFlames = GD.Load<Material>("res://visual_effects/flame_shell.tres");
    private static readonly Material _immolationFlames = GD.Load<Material>("res://visual_effects/flame_shell_hot.tres");

    // Frostburn: the same fire, burning cold.
    private static readonly Material _frostburnGlow = GD.Load<Material>("res://enemies/visual_effects/burning_glow_cold.tres");
    private static readonly Material _frostburnFlames = GD.Load<Material>("res://visual_effects/flame_shell_cold.tres");

    private static readonly CylinderMesh _flameShellMesh = new()
    {
        TopRadius = 1f,
        BottomRadius = 1f,
        Height = 1f,
        CapTop = false,
        CapBottom = false
    };

    // The flame shell's size against the body capsule: a little wider, and tall enough for the flames
    // to lick above the head.
    private const float FlameShellWidth = 1.15f;
    private const float FlameShellHeight = 1.25f;

    private bool _isDead;
    private readonly List<Debuff> _debuffs = new List<Debuff>();
    private readonly List<MeshInstance3D> _bodyMeshes = new List<MeshInstance3D>();
    private MeshInstance3D _flameShell;
    private Material _appliedOverlay;

    public bool IsDead => _isDead;
    public bool IsDestroyed => _isDead;

    // The host's own health as a share of the maximum - read by things that run on the host, like an
    // execute's threshold.
    public float HealthFraction => CurrentHealth / MaxHealth;
    public Tag? Status { get; private set; }
    public IReadOnlyList<Debuff> Debuffs => _debuffs;

    // Remaining travel distance to the objective. Only meaningful for enemies that follow a lane
    // (WalkingEnemy updates it); anything else just leaves it at the default, which keeps it from
    // ever winning a ClosestToGoal targeting comparison.
    public float DistanceToGoal { get; protected set; } = float.MaxValue;

    // Host only: time since this enemy last took damage, attacked or got closer to its goal.
    public float SecondsIdle { get; private set; }

    protected void MarkActive()
    {
        SecondsIdle = 0f;
    }

    public float CurrentHealth { get; protected set; }

    // Only the host simulates an enemy - AI, debuffs, death and what it pays out. Everywhere else it's
    // a copy its MultiplayerSynchronizer keeps in step.
    public bool IsSimulatedHere => IsMultiplayerAuthority();

    // What copies need from the host, synced by the enemy's MultiplayerSynchronizer.
    public float SyncedHealth
    {
        get => CurrentHealth;
        set
        {
            // Health only rises through something the local guess can't know about (a heal, a
            // dummy's reset), so the guess is stale.
            if (value > CurrentHealth)
            {
                _predictionExpiresAt = 0.0;
            }

            CurrentHealth = value;
        }
    }

    // Long enough to cover a round trip through Steam's relay, so the host's result arrives before
    // the guess lapses; short enough that a hit the host rejected doesn't linger on the bar.
    private const double HitPredictionSeconds = 0.5;

    private float _predictedHealth;
    private double _predictionExpiresAt;

    private static double Now => Time.GetTicksMsec() / 1000.0;

    // A copy's bar shows its own player's hits before the host confirms them. The lower value wins,
    // since the host's number drops below the guess once it includes the hit plus anyone else's.
    private float DisplayedHealth => Now < _predictionExpiresAt ? Mathf.Min(CurrentHealth, _predictedHealth) : CurrentHealth;

    // -1 for no Status.
    public int SyncedStatus
    {
        get => Status.HasValue ? (int)Status.Value : -1;
        set => Status = value < 0 ? null : (Tag)value;
    }

    private DebuffType _copyDebuffTypes;

    // Which types of debuff are on this enemy. Read live where it's simulated; a copy holds no
    // debuffs, so it keeps the summary its synchronizer last brought.
    public DebuffType DebuffTypes
    {
        get
        {
            if (!IsSimulatedHere)
            {
                return _copyDebuffTypes;
            }

            DebuffType types = DebuffType.None;

            foreach (Debuff debuff in _debuffs)
            {
                if (!debuff.IsRecovering)
                {
                    types |= debuff.Type;
                }
            }

            return types;
        }
    }

    // DebuffTypes as one number, for the synchronizer.
    public int SyncedDebuffTypes
    {
        get => (int)DebuffTypes;
        set => _copyDebuffTypes = (DebuffType)value;
    }

    public bool HasDebuff(DebuffType types) => (DebuffTypes & types) != 0;

    // Host only: copies aren't told about recovering ailments.
    public bool IsRecoveringFrom(DebuffType type)
    {
        foreach (Debuff debuff in _debuffs)
        {
            if (debuff.Type == type && debuff.IsRecovering)
            {
                return true;
            }
        }

        return false;
    }

    private float _copyCritChanceBonus;

    // Added to a Sentinel's chance to crit this enemy. Crits are rolled on the attacker's machine, so
    // a copy needs the amount, not only which debuffs are present.
    public float CritChanceBonus
    {
        get
        {
            if (!IsSimulatedHere)
            {
                return _copyCritChanceBonus;
            }

            float bonus = 0f;

            foreach (Debuff debuff in _debuffs)
            {
                if (!debuff.IsRecovering)
                {
                    bonus += debuff.CritChanceBonus;
                }
            }

            return bonus;
        }
    }

    // CritChanceBonus, for the synchronizer.
    public float SyncedCritChanceBonus
    {
        get => CritChanceBonus;
        set => _copyCritChanceBonus = value;
    }

    // Locked down: no steering, turning or attacking. Checked against the debuff types rather than the
    // list, so a copy - which only has the synced types - agrees with the host.
    private const DebuffType ActionPreventing = DebuffType.Frozen | DebuffType.Electrocuted | DebuffType.KnockedDown | DebuffType.Lifted | DebuffType.Swept;

    public bool IsActionPrevented => HasDebuff(ActionPreventing);

    public Vector3 CenterMass => GlobalPosition + Vector3.Up * CenterMassHeight;
    public Vector3 AimPoint => CenterMass;

    // Optional - an enemy with no HeadCollision wired (e.g. TrainingDummy) just never registers a
    // headshot. Checked as its own ray-vs-box test against the head hitbox's actual volume, rather
    // than relying on which shape a raycast's closest-hit result reports - the head box sits mostly
    // inside/behind the body capsule's own silhouette, so it's rarely ever the *closest* shape a
    // raycast finds even when a shot's line genuinely passes through it.
    public bool IsHeadshot(Vector3 rayOrigin, Vector3 rayEnd)
    {
        if (HeadCollision == null || HeadCollision.Shape is not BoxShape3D boxShape)
        {
            return false;
        }

        Transform3D toLocal = HeadCollision.GlobalTransform.AffineInverse();
        Vector3 localOrigin = toLocal * rayOrigin;
        Vector3 localEnd = toLocal * rayEnd;

        Aabb headBounds = new Aabb(-boxShape.Size / 2f, boxShape.Size);
        return headBounds.IntersectsSegment(localOrigin, localEnd);
    }

    private const float WeakPointHitRadius = 0.18f;

    protected LevelContext Level { get; private set; }

    private readonly List<MeshInstance3D> _activeWeakPoints = new List<MeshInstance3D>();

    // Head is always included when wired, so there's always a guaranteed high-value target; the
    // rest are drawn at random, at most one per remaining body part, from whichever markers this
    // enemy actually has - optional per enemy, same as HeadCollision.
    public void ExposeWeakPoints(int count)
    {
        ClearWeakPoints();

        if (HeadWeakPoint != null)
        {
            ActivateWeakPoint(HeadWeakPoint);
            count--;
        }

        List<MeshInstance3D> candidates = new List<MeshInstance3D> { BodyWeakPoint, ArmLWeakPoint, ArmRWeakPoint, LegLWeakPoint, LegRWeakPoint };
        candidates.RemoveAll(spot => spot == null);

        for (int i = 0; i < count && candidates.Count > 0; i++)
        {
            int index = GD.RandRange(0, candidates.Count - 1);
            ActivateWeakPoint(candidates[index]);
            candidates.RemoveAt(index);
        }
    }

    public void ClearWeakPoints()
    {
        foreach (MeshInstance3D spot in _activeWeakPoints)
        {
            spot.Visible = false;
        }

        _activeWeakPoints.Clear();
    }

    // Same geometric-proximity approach as IsHeadshot - checks how close the shot's line passes to
    // the marker rather than requiring a real physics hit.
    public bool IsWeakPointHit(Vector3 rayOrigin, Vector3 rayEnd)
    {
        foreach (MeshInstance3D spot in _activeWeakPoints)
        {
            if (GeometryUtils.DistanceSquaredToSegment(spot.GlobalPosition, rayOrigin, rayEnd) <= WeakPointHitRadius * WeakPointHitRadius)
            {
                return true;
            }
        }

        return false;
    }

    private void ActivateWeakPoint(MeshInstance3D spot)
    {
        spot.Visible = true;
        _activeWeakPoints.Add(spot);
    }

    public Vector3 GetJitteredCenterMass(float jitterAmount)
    {
        Vector3 jitter = new Vector3(
            (float)GD.RandRange(-jitterAmount, jitterAmount),
            (float)GD.RandRange(-jitterAmount, jitterAmount),
            (float)GD.RandRange(-jitterAmount, jitterAmount)
        );

        return CenterMass + jitter;
    }

    public override void _Ready()
    {
        CurrentHealth = MaxHealth;
        Level = LevelContext.Current;
        BuildBurnVisuals();
        BuildBlisterBubbles();

        // Group membership is for editor / remote-debugger inspection only — code paths that need
        // living enemies go through LevelContext.Enemies, which excludes ragdolls.
        AddToGroup(Groups.Enemies);
        Level.Enemies.Register(this);

        HealthBar.SetFraction(1f);
        RefreshHealthBarVisibility();

        if (Level.IsWeakPointVisorActive)
        {
            ExposeWeakPoints(Level.WeakPointVisorCount);
        }
    }

    public void RefreshHealthBarVisibility()
    {
        HealthBar.BarVisible = DebugSettings.ShowEnemyHealthBars;
    }

    // Safety net for enemies freed without dying. Unregistering twice is a no-op, so the Die() path
    // unregistering first is unaffected.
    public override void _ExitTree()
    {
        Level.Enemies.Unregister(this);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsSimulatedHere)
        {
            SecondsIdle += (float)delta;
            TickDebuffs((float)delta);
        }
        else
        {
            HealthBar.SetFraction(DisplayedHealth / MaxHealth);
        }

        UpdateStatusGem();
        UpdateAilmentVisuals();
    }

    private void UpdateStatusGem()
    {
        HealthBar.SetGem(Status.HasValue ? DamageTypeColors.GetStatusColor(Status.Value) : null);
    }

    // Every machine, off the synced debuff types. All of it switches off once the enemy is dead.
    private void UpdateAilmentVisuals()
    {
        UpdateBodyOverlay();
        UpdateBlisterVisual();
        UpdateShockVisual();
        ShowParticles(ref _drenchedDrips, _drenchedDripsScene, !_isDead && HasDebuff(DebuffType.Drenched));
        ShowParticles(ref _chillMist, _chillMistScene, !_isDead && HasDebuff(DebuffType.Chill));
    }

    private void UpdateShockVisual()
    {
        bool shocked = !_isDead && HasDebuff(DebuffType.Shock);

        if (_shockArcs == null)
        {
            if (!shocked || BodyCollision?.Shape is not CapsuleShape3D capsule)
            {
                return;
            }

            _shockArcs = _shockArcsScene.Instantiate<ShockArcs>();
            _shockArcs.Position = BodyCollision.Position;
            _shockArcs.FitTo(capsule);
            AddChild(_shockArcs);
        }

        _shockArcs.SetActive(shocked);
    }

    // Built the first time they're needed, since most enemies never carry most ailments.
    private void ShowParticles(ref GpuParticles3D particles, PackedScene scene, bool shown)
    {
        if (particles == null)
        {
            if (!shown)
            {
                return;
            }

            particles = AddBodyParticles(scene);
        }

        if (particles.Emitting != shown)
        {
            particles.Emitting = shown;
        }
    }

    private GpuParticles3D AddBodyParticles(PackedScene scene)
    {
        GpuParticles3D particles = scene.Instantiate<GpuParticles3D>();

        if (BodyCollision?.Shape is CapsuleShape3D capsule)
        {
            // A copy - the scene's process material is shared by every enemy.
            ParticleProcessMaterial material = (ParticleProcessMaterial)particles.ProcessMaterial.Duplicate();
            material.EmissionBoxExtents = new Vector3(capsule.Radius, capsule.Height * 0.45f, capsule.Radius);
            particles.ProcessMaterial = material;
            particles.Position = BodyCollision.Position;
        }

        AddChild(particles);
        return particles;
    }

    // Collected before any subclass adds visuals of its own, so only the body's meshes are found. Weak
    // points and the health bar keep their own look.
    private void BuildBurnVisuals()
    {
        foreach (Node node in FindChildren("*", nameof(MeshInstance3D), true, false))
        {
            if (node is MeshInstance3D mesh && !IsWeakPoint(mesh) && !HealthBar.IsAncestorOf(mesh))
            {
                _bodyMeshes.Add(mesh);
            }
        }

        if (BodyCollision?.Shape is not CapsuleShape3D capsule)
        {
            return;
        }

        // Its bottom at the capsule's, rising past the top.
        _flameShell = new MeshInstance3D
        {
            Mesh = _flameShellMesh,
            Scale = new Vector3(capsule.Radius * FlameShellWidth, capsule.Height * FlameShellHeight, capsule.Radius * FlameShellWidth),
            Position = BodyCollision.Position + Vector3.Up * capsule.Height * (FlameShellHeight - 1f) / 2f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        AddChild(_flameShell);
    }

    // A few bubbles half-sunk into the body's surface, shown while a blister waits to pop. Seeded by
    // name, so they sit in the same places on every machine.
    private void BuildBlisterBubbles()
    {
        if (BodyCollision?.Shape is not CapsuleShape3D capsule)
        {
            return;
        }

        RandomNumberGenerator random = new() { Seed = (ulong)GD.Hash(Name) };
        float size = capsule.Radius * BlisterBubbleSize;
        SphereMesh mesh = new() { Radius = size, Height = size * 2f, RadialSegments = 8, Rings = 4, Material = _blisterBubbleMaterial };

        for (int i = 0; i < BlisterBubbleCount; i++)
        {
            float angle = random.RandfRange(0f, Mathf.Tau);
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float height = random.RandfRange(-0.3f, 0.3f) * capsule.Height;

            MeshInstance3D bubble = new()
            {
                Mesh = mesh,
                Position = BodyCollision.Position + outward * capsule.Radius + Vector3.Up * height,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false
            };

            AddChild(bubble);
            _blisterBubbles.Add(bubble);
        }
    }

    // Each bubble swells and shrinks out of step with the others.
    private void UpdateBlisterVisual()
    {
        bool blistered = !_isDead && HasDebuff(DebuffType.Blistered);
        float time = Time.GetTicksMsec() / 1000f;

        for (int i = 0; i < _blisterBubbles.Count; i++)
        {
            MeshInstance3D bubble = _blisterBubbles[i];
            bubble.Visible = blistered;

            if (blistered)
            {
                bubble.Scale = Vector3.One * (1f + BlisterPulseAmount * Mathf.Sin(time * BlisterPulseSpeed + i * 1.7f));
            }
        }
    }

    // Host only, from a Blister being consumed - copies hold no debuffs, so every machine is told.
    public void ShowBlisterPop()
    {
        Rpc(MethodName.ReceiveBlisterPop);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveBlisterPop()
    {
        Vector3 size = BodyCollision?.Shape is CapsuleShape3D capsule
            ? new Vector3(capsule.Radius * 2f, capsule.Height * 0.5f, capsule.Radius * 2f)
            : Vector3.One * 0.6f;

        DeathParticles.Spawn(_blisterPopScene, new Aabb(CenterMass - size / 2f, size), Vector3.Zero);
    }

    private bool IsWeakPoint(MeshInstance3D mesh) =>
        mesh == HeadWeakPoint || mesh == BodyWeakPoint || mesh == ArmLWeakPoint
        || mesh == ArmRWeakPoint || mesh == LegLWeakPoint || mesh == LegRWeakPoint;

    // One overlay at a time, the most dramatic first. Only written on a change.
    private void UpdateBodyOverlay()
    {
        DebuffType types = _isDead ? DebuffType.None : DebuffTypes;
        Material overlay = null;
        Material flames = null;

        if ((types & DebuffType.Immolation) != 0)
        {
            overlay = _immolationGlow;
            flames = _immolationFlames;
        }
        else if ((types & DebuffType.Frostburn) != 0)
        {
            overlay = _frostburnGlow;
            flames = _frostburnFlames;
        }
        else if ((types & DebuffType.Burn) != 0)
        {
            overlay = _burningGlow;
            flames = _burningFlames;
        }
        else if ((types & DebuffType.Chill) != 0)
        {
            overlay = _frostBody;
        }
        else if ((types & DebuffType.Drenched) != 0)
        {
            overlay = _wetBody;
        }

        if (overlay == _appliedOverlay)
        {
            return;
        }

        _appliedOverlay = overlay;

        foreach (MeshInstance3D mesh in _bodyMeshes)
        {
            if (IsInstanceValid(mesh))
            {
                mesh.MaterialOverlay = overlay;
            }
        }

        if (_flameShell != null)
        {
            _flameShell.MaterialOverride = flames;
            _flameShell.Visible = flames != null;
        }
    }

    public void TakeDamage(Hit hit)
    {
        if (_isDead)
        {
            return;
        }

        // A copy can't resolve a hit. The dealer's bar drops straight away; the host applies the
        // damage, sends the dealer their number, and the result syncs back. Death waits for the host.
        if (!IsSimulatedHere)
        {
            _predictedHealth = Mathf.Max(DisplayedHealth - hit.Damage.Total, 0f);
            _predictionExpiresAt = Now + HitPredictionSeconds;
            RpcId(1, MethodName.ReceiveForwardedHit, hit.Damage.ToNetwork(), (int)hit.Type, hit.RagdollImpulse);
            return;
        }

        ResolveHit(hit);
    }

    // Credited to whoever sent it. Rune on-hits don't travel: only Rituals carry them, and the host
    // runs every Ritual.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveForwardedHit(float[] damage, int type, Vector3 ragdollImpulse)
    {
        PlayerId dealer = NetworkSession.Instance.SenderSeat;

        if (_isDead || !IsSimulatedHere || dealer == default)
        {
            return;
        }

        ResolveHit(new Hit
        {
            Damage = DamagePacket.FromNetwork(damage),
            Attribution = AttributionFor(dealer),
            Type = (HitType)type,
            RagdollImpulse = ragdollImpulse
        });
    }

    private void ResolveHit(Hit hit)
    {
        if (hit.Spell.ChosenTarget == this && hit.Spell.TargetingRune?.BoostsHitOn(this) == true)
        {
            hit.Damage *= 1f + hit.Spell.TargetingRune.MoreDamageToTarget;
        }

        // Backwards, like the other debuff passes.
        for (int i = _debuffs.Count - 1; i >= 0; i--)
        {
            hit.Damage = _debuffs[i].ModifyIncomingDamage(this, hit);
        }

        DamagePacket amount = hit.Damage;
        bool statusConsumed = false;
        Tag? statusBefore = Status;

        if (hit.Spell.OnHitRunes != null)
        {
            OnHitContext onHit = new OnHitContext
            {
                Target = this,
                Damage = amount,
                SpellTags = hit.Spell.SpellTags,
                Attribution = hit.Attribution
            };

            foreach (OnHitRune rune in hit.Spell.OnHitRunes)
            {
                // |= rather than ||= - every rune runs, since one that adds an effect of its own
                // still has work to do after a reaction has already claimed the Status.
                statusConsumed |= rune.OnHit(onHit);
            }
        }

        float healthBefore = Mathf.Max(CurrentHealth, 0f);
        CurrentHealth -= amount.Total;
        HealthBar.SetFraction(CurrentHealth / MaxHealth);
        MarkActive();
        OnDamageTaken(amount);
        RouteDamageNumber(hit);

        if (hit.SetsStatus)
        {
            if (statusConsumed)
            {
                Status = null;
            }
            else
            {
                Tag? dominantElement = amount.DominantElement;
                if (dominantElement.HasValue)
                {
                    Status = dominantElement;
                }
            }
        }

        if (hit.NotifiesDebuffs)
        {
            NotifyDebuffsOfDamage(hit);
        }

        if (CurrentHealth <= 0f)
        {
            Die(hit.RagdollImpulse, hit.DeathStyle ?? DeathStyleFor(hit.Damage));
        }

        CreditRitual(hit, Mathf.Min(amount.Total, healthBefore), _isDead);

        // Last, so anything these start - a swirl's burst, an after-hit rune's own hits, this enemy's
        // included - lands on a finished hit rather than one still resolving.
        if (hit.Spell.OnHitRunes != null)
        {
            AfterHitContext afterHit = new AfterHitContext
            {
                Target = this,
                Damage = amount,
                SpellTags = hit.Spell.SpellTags,
                Attribution = hit.Attribution,
                StatusBefore = statusBefore,
                Killed = _isDead
            };

            foreach (OnHitRune rune in hit.Spell.OnHitRunes)
            {
                rune.AfterHit(afterHit);
            }
        }

        if (hit.Spell.ResonancePulse != null)
        {
            RitualResonance.PulseNeighbours(hit.Spell.ResonancePulse, this);
        }

        // A Status a reaction rune already spent isn't there to swirl.
        if (!statusConsumed)
        {
            Swirl.TryTrigger(this, hit, statusBefore);
        }
    }

    // A Health Link copy is the Soldier's doing, not the Ritual's.
    private static void CreditRitual(Hit hit, float effective, bool killed)
    {
        if (hit.Type != HitType.Mirrored && hit.Attribution.Source is Ritual ritual && IsInstanceValid(ritual))
        {
            ritual.Stats.RecordHit(effective, hit.Damage.Total - effective, killed);
        }
    }

    // Each player sees the numbers credited to them, always as the host resolved them. A hit with no
    // player behind it counts as the host's.
    private void RouteDamageNumber(Hit hit)
    {
        PlayerId credited = hit.Attribution.Player ?? PlayerProfiles.HostId;

        if (credited == PlayerProfiles.LocalId)
        {
            ShowDamageNumber(hit.Damage);
        }
        else if (NetworkSession.Instance.IsSeatFilled(credited))
        {
            // In the hub, where builds get tested, every number arrives. In a match a dropped one is
            // skipped rather than shown late.
            StringName receiver = Level.Match == null ? MethodName.ReceiveDamageNumberReliable : MethodName.ReceiveDamageNumber;
            RpcId(NetworkSession.Instance.PeerOf(credited), receiver, hit.Damage.ToNetwork());
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ReceiveDamageNumber(float[] damage)
    {
        ShowDamageNumber(DamagePacket.FromNetwork(damage));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveDamageNumberReliable(float[] damage)
    {
        ShowDamageNumber(DamagePacket.FromNetwork(damage));
    }

    // Kills outright with an ordinary hit for whatever health is left, so death, kill credit and the
    // damage number all go the usual way. Host only. Unmarked, so it sets no Status of its own.
    public void Execute(Attribution attribution, Tag element, DeathStyle? deathStyle = null)
    {
        DamagePacket damage = new DamagePacket { IsTrueDamage = true };
        damage.AddElement(element, CurrentHealth);
        TakeDamage(new Hit { Damage = damage, Attribution = attribution, Type = HitType.Unmarked, DeathStyle = deathStyle });
    }

    // Sets this enemy's Status outright, for something that marks it without landing a hit. Host only,
    // like the ground effects that call it.
    public void SetStatus(Tag element)
    {
        Status = element;
    }

    // Takes this enemy's Status outright, for something that spends it without landing a hit.
    public Tag? RemoveStatus()
    {
        Tag? removed = Status;
        Status = null;

        if (removed.HasValue && !IsSimulatedHere)
        {
            RpcId(1, MethodName.ReceiveStatusRemoved);
        }

        return removed;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveStatusRemoved()
    {
        if (IsSimulatedHere && NetworkSession.Instance.SenderSeat != default)
        {
            Status = null;
        }
    }

    // Backwards, like TickDebuffs: a hook can reach back into this list, and this can itself run
    // from inside TickDebuffs when a damage-over-time tick is the hit that landed.
    private void NotifyDebuffsOfDamage(Hit hit)
    {
        for (int i = _debuffs.Count - 1; i >= 0; i--)
        {
            _debuffs[i].OnHostDamaged(this, hit);
        }
    }

    // False when the incoming debuff lost to one already in its slot, so a caller can tell whether
    // its effect actually landed. At most one occupant per slot, since every add resolves.
    public bool ApplyDebuff(Debuff debuff)
    {
        // A copy holds no debuffs; the host applies it, and it's assumed to land.
        if (!IsSimulatedHere)
        {
            Godot.Collections.Array data = debuff.ToNetwork();

            if (data != null)
            {
                RpcId(1, MethodName.ReceiveDebuff, data);
            }

            return true;
        }

        debuff.OnApplying(this);

        for (int i = 0; i < _debuffs.Count; i++)
        {
            if (!debuff.OccupiesSameSlotAs(_debuffs[i]))
            {
                continue;
            }

            if (debuff.ResolveAgainst(_debuffs[i]) == DebuffApplication.Discard)
            {
                return false;
            }

            _debuffs.RemoveAt(i);
            _debuffs.Add(debuff);
            return true;
        }

        _debuffs.Add(debuff);
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveDebuff(Godot.Collections.Array data)
    {
        PlayerId sender = NetworkSession.Instance.SenderSeat;

        if (_isDead || !IsSimulatedHere || sender == default)
        {
            return;
        }

        Debuff debuff = Debuff.FromNetwork(data, AttributionFor(sender));

        if (debuff != null)
        {
            ApplyDebuff(debuff);
        }
    }

    public void RequestHealthLink(Enemy partner, float duration, float mirrorPercent)
    {
        RpcId(1, MethodName.ReceiveHealthLink, GetPathTo(partner), duration, mirrorPercent);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveHealthLink(NodePath partnerPath, float duration, float mirrorPercent)
    {
        if (IsSimulatedHere && NetworkSession.Instance.SenderSeat != default)
        {
            HealthLinkDebuff.Link(this, GetNodeOrNull<Enemy>(partnerPath), duration, mirrorPercent);
        }
    }

    // What a sender's hit or debuff is credited to - their seat, and their Sentinel on this machine.
    private Attribution AttributionFor(PlayerId seat) =>
        new Attribution { Player = seat, Source = Level.Sentinels.GetValueOrDefault(seat) };

    public void RemoveDebuff(Debuff debuff)
    {
        _debuffs.Remove(debuff);
    }

    // The Sentinel a taunt is forcing this enemy to attack, if any.
    public Sentinel ForcedTarget
    {
        get
        {
            foreach (Debuff debuff in _debuffs)
            {
                if (debuff is TauntedDebuff taunt && taunt.ActiveTaunter != null)
                {
                    return taunt.ActiveTaunter;
                }
            }

            return null;
        }
    }

    // Every debuff's SpeedMultiplier folded together. Multiplicative, so two independent slows
    // compound toward zero rather than summing past a full stop.
    public float DebuffSpeedMultiplier
    {
        get
        {
            float multiplier = 1f;

            foreach (Debuff debuff in _debuffs)
            {
                if (!debuff.IsRecovering)
                {
                    multiplier *= debuff.SpeedMultiplier;
                }
            }

            return multiplier;
        }
    }

    // Universal death handling: unregister, hide the health bar, stop simulating, disable
    // collision - and where the enemy is simulated, pay out rewards/loot and free after a delay. A
    // subclass with more to do on death (ragdoll physics) overrides this and calls base.Die() first -
    // see WalkingEnemy. A subclass that shouldn't die at all (a training dummy) overrides this and
    // skips base entirely.
    public virtual void Die(Vector3 ragdollImpulse, DeathStyle style)
    {
        if (_isDead)
        {
            return;
        }

        _isDead = true;
        Level.Enemies.Unregister(this);
        HealthBar.Visible = false;
        SetPhysicsProcess(false);
        BodyCollision.Disabled = true;

        if (HeadCollision != null)
        {
            HeadCollision.Disabled = true;
        }

        // Physics processing stops with death, so nothing else would clear these.
        UpdateAilmentVisuals();

        // The ragdoll takes over from wherever a copy is being shown.
        GetNodeOrNull<MotionPlayback>("Motion")?.Stop();

        DeathEffect effect = DeathEffect.For(style);
        float corpseLifetime = RagdollCleanupDelay;

        if (effect != null)
        {
            effect.Play(this, HandBodyToDeathEffect(effect.BodyMaterial), ragdollImpulse);
            corpseLifetime = effect.Duration;
        }

        // A copy only shows the death. The host pays out, tells the copies, and later frees the body,
        // which removes it everywhere - its synchronizer going first, so no update arrives for a body
        // another machine has already removed.
        if (!IsSimulatedHere)
        {
            return;
        }

        EventBus.Instance.EmitSignal(EventBus.SignalName.EnemyKilled, ManaReward, GoldReward, GlobalPosition, DropChance, LootRolls);
        GetNodeOrNull("MultiplayerSynchronizer")?.QueueFree();
        Rpc(MethodName.ReceiveDeath, ragdollImpulse, (int)style);
        GetTree().CreateTimer(corpseLifetime).Timeout += QueueFree;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveDeath(Vector3 ragdollImpulse, int style)
    {
        Die(ragdollImpulse, (DeathStyle)style);
    }

    private static DeathStyle DeathStyleFor(DamagePacket killingBlow) => killingBlow.LeadingElement switch
    {
        Tag.Fire => DeathStyle.Burn,
        Tag.Cold => DeathStyle.Freeze,
        Tag.Lightning => DeathStyle.Fry,
        Tag.Water => DeathStyle.Sink,
        Tag.Wind => DeathStyle.Gust,
        _ => DeathStyle.Plain
    };

    // The body overlay, flame shell and weak points come off, since they'd stay as they are while the
    // body changes under them. Each mesh passes its own color to the effect as base_color.
    private IReadOnlyList<MeshInstance3D> HandBodyToDeathEffect(Material material)
    {
        ClearWeakPoints();

        if (_flameShell != null)
        {
            _flameShell.Visible = false;
        }

        List<MeshInstance3D> body = new List<MeshInstance3D>();

        foreach (MeshInstance3D mesh in _bodyMeshes)
        {
            if (!IsInstanceValid(mesh))
            {
                continue;
            }

            Color color = mesh.GetActiveMaterial(0) is BaseMaterial3D rest ? rest.AlbedoColor : Colors.White;
            mesh.MaterialOverlay = null;
            mesh.MaterialOverride = material;
            mesh.SetInstanceShaderParameter("base_color", color);
            body.Add(mesh);
        }

        return body;
    }

    // A non-lethal shove from outside - a pylon, a shield slam - in kg·m/s. A copy passes it to the
    // host.
    public void ApplyKnockback(Vector3 impulse)
    {
        if (IsSimulatedHere)
        {
            ResolveKnockback(impulse);
        }
        else
        {
            RpcId(1, MethodName.ReceiveKnockback, impulse);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveKnockback(Vector3 impulse)
    {
        if (IsSimulatedHere && NetworkSession.Instance.SenderSeat != default)
        {
            ResolveKnockback(impulse);
        }
    }

    // No-op for an enemy that can't be moved, like the training dummy.
    protected virtual void ResolveKnockback(Vector3 impulse)
    {
    }

    // Host only. hold is what keeps it held. False when it can't be carried right now, or ever - only
    // a walking enemy can.
    public virtual bool TryCarry(HardCCAilment hold) => false;

    // Where a carried enemy should be held, renewed every physics step by whatever holds it, and how
    // fast it's thrown when let go.
    public virtual void CarryTo(Vector3 point, Vector3 releaseVelocity = default)
    {
    }

    // Host only. Adds to this physics step's movement without interrupting it, unlike a knockback, so
    // whatever drags an enemy calls this every step.
    public virtual void Drag(Vector3 velocity)
    {
    }

    // No-op by default — only an enemy with a ragdoll-capable rig (WalkingEnemy) does anything here.
    public virtual void ApplyExtraRagdollImpulse(Vector3 impulse)
    {
    }

    // Spin a broken-off part tumbles with, in radians per second on each axis at most.
    private const float DetachedPartSpin = 4f;

    // The body mesh for a part: the one sharing its weak point's parent, the bone attachment for that
    // part. Null when the enemy has no such part, or it has already come off.
    public MeshInstance3D BodyMeshFor(BodyPart part)
    {
        Node attachment = WeakPointFor(part)?.GetParent();

        if (attachment == null)
        {
            return null;
        }

        foreach (MeshInstance3D mesh in _bodyMeshes)
        {
            if (IsInstanceValid(mesh) && mesh.GetParent() == attachment)
            {
                return mesh;
            }
        }

        return null;
    }

    private MeshInstance3D WeakPointFor(BodyPart part) => part switch
    {
        BodyPart.Torso => BodyWeakPoint,
        BodyPart.Head => HeadWeakPoint,
        BodyPart.ArmL => ArmLWeakPoint,
        BodyPart.ArmR => ArmRWeakPoint,
        BodyPart.LegL => LegLWeakPoint,
        _ => LegRWeakPoint
    };

    // Breaks a part off the dead body: its mesh moves onto a loose rigid body of its own, thrown out
    // from the torso and leaning along push, with impulse in kg·m/s. Whatever the rest of the body is
    // doing carries on without it. Purely visual, so every machine does its own.
    public void DetachPart(BodyPart part, Vector3 push, float impulse)
    {
        MeshInstance3D mesh = BodyMeshFor(part);

        if (mesh == null)
        {
            return;
        }

        Aabb box = mesh.GetAabb();
        MeshInstance3D torso = BodyMeshFor(BodyPart.Torso);
        Vector3 torsoCenter = torso != null ? torso.GlobalTransform * torso.GetAabb().GetCenter() : CenterMass;
        Vector3 away = mesh.GlobalTransform * box.GetCenter() - torsoCenter;
        away.Y = 0f;

        RigidBody3D piece = new RigidBody3D
        {
            TopLevel = true,
            CollisionLayer = PhysicsLayers.Ragdoll,
            CollisionMask = PhysicsLayers.World
        };
        piece.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = box.Size }, Position = box.GetCenter() });
        AddChild(piece);
        piece.GlobalTransform = mesh.GlobalTransform;
        mesh.Reparent(piece);

        // Set outright rather than applied as an impulse, which a body only just entering the space
        // could lose.
        piece.LinearVelocity = (away.Normalized() + push + Vector3.Up * 0.5f).Normalized() * impulse / piece.Mass;
        piece.AngularVelocity = new Vector3(
            (float)GD.RandRange(-1.0, 1.0), (float)GD.RandRange(-1.0, 1.0), (float)GD.RandRange(-1.0, 1.0)) * DetachedPartSpin;
    }

    // For a subclass that wants to know it just took damage (TrainingDummy's DPS readout). Runs only
    // where the enemy is simulated.
    protected virtual void OnDamageTaken(DamagePacket amount)
    {
    }

    // A floating number colored by the hit's dominant element.
    private void ShowDamageNumber(DamagePacket amount)
    {
        bool enabled = amount.Source == DamageSource.Weapon ? DebugSettings.ShowWeaponDamageNumbers : DebugSettings.ShowRitualDamageNumbers;
        if (!enabled || FloatingTextScene == null)
        {
            return;
        }

        // An infused Wind hit - Wind plus exactly one other element - shows each part in its own
        // color. Every other mix stays one number, so many-element hits don't bury the screen.
        if (TrySplitInfusedWind(amount, out DamagePacket wind, out DamagePacket infusion))
        {
            SpawnDamageNumber(wind);
            SpawnDamageNumber(infusion);
            return;
        }

        SpawnDamageNumber(amount);
    }

    private void SpawnDamageNumber(DamagePacket amount)
    {
        (Color fill, Color outline) = DamageTypeColors.GetForDamage(amount);
        Level.DamageNumbers.Add(FloatingTextScene, Level.LevelRoot, GetJitteredCenterMass(0.2f), amount.Total, fill, outline, amount.IsCrit);
    }

    private static bool TrySplitInfusedWind(DamagePacket amount, out DamagePacket wind, out DamagePacket infusion)
    {
        wind = default;
        infusion = default;
        Tag? element = amount.DominantElement;

        if (amount.WindDamage <= 0f || amount.PhysicalDamage > 0f || element == null)
        {
            return false;
        }

        // Exactly one other element: everything that isn't Wind is that one.
        float rest = amount.Total - amount.WindDamage;

        if (!Mathf.IsEqualApprox(amount.Get(element.Value), rest))
        {
            return false;
        }

        wind = new DamagePacket { Origin = amount.Origin, Source = amount.Source, IsCrit = amount.IsCrit, WindDamage = amount.WindDamage };
        infusion = new DamagePacket { Origin = amount.Origin, Source = amount.Source, IsCrit = amount.IsCrit };
        infusion.AddElement(element.Value, rest);
        return true;
    }

    private void TickDebuffs(float delta)
    {
        for (int i = _debuffs.Count - 1; i >= 0; i--)
        {
            if (!_debuffs[i].Tick(this, delta))
            {
                _debuffs.RemoveAt(i);
            }
        }
    }
}
