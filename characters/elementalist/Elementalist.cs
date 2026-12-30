using Godot;
using System.Collections.Generic;

public partial class Elementalist : Sentinel
{
    // One per element.
    [Export] public Godot.Collections.Array<StaffAttack> Attacks { get; private set; } = new();
    [Export] public Node3D StaffTip { get; private set; }
    [Export] public MeshInstance3D Crystal { get; private set; }
    [Export] public ElementSwapAbility Swap { get; private set; }
    [Export] public EmpowerAbility Empower { get; private set; }
    [Export] public EmpoweredVisual EmpoweredVisual { get; private set; }
    [Export] public ElementAura Aura { get; private set; }
    [Export] public float EmpoweredCrystalScale { get; private set; } = 1.5f;
    [Export] public float CrystalGlowEnergy { get; private set; } = 2f;
    // How far the staff leans forward when looking level.
    [Export] public float StaffLeanDegrees { get; private set; } = 20f;
    [Export] public float MaxStaffForwardDegrees { get; private set; } = 80f;
    [Export] public float MaxStaffBackDegrees { get; private set; } = 30f;

    [Export] public float NormalFov { get; private set; } = 75f;
    [Export] public float ZoomFov { get; private set; } = 60f;
    [Export] public float NormalSpringLength { get; private set; } = 5f;
    [Export] public float ZoomSpringLength { get; private set; } = 3.5f;
    [Export] public float ZoomSensitivityMultiplier { get; private set; } = 0.75f;
    [Export] public float ZoomTransitionSpeed { get; private set; } = 10f;

    // A share of the hit's own Fire damage.
    [Export] public float BurnDamageFraction { get; private set; } = 0.3f;
    [Export] public float ChillPercent { get; private set; } = 0.3f;
    [Export] public float ShockPercent { get; private set; } = 0.15f;
    [Export] public float DrenchedCritChance { get; private set; } = 0.1f;
    [Export] public float AilmentDuration { get; private set; } = 3f;

    public override CharacterId Id => CharacterId.Elementalist;

    public Tag Element { get; private set; } = Tag.Fire;

    // For the synchronizer. Can arrive before _Ready, which applies it.
    public int SyncedElement
    {
        get => (int)Element;
        set => SetElement((Tag)value);
    }

    // For the synchronizer. Can arrive before _Ready, which applies it.
    public bool SyncedEmpowered
    {
        get => _isEmpowered;
        set => SetEmpowered(value);
    }

    private const float GroundSearchRise = 0.1f;
    private const float GroundSearchDepth = 50f;
    // Backs off whatever the crosshair is on, so aiming at a wall lands in front of it.
    private const float ImpactBackoff = 0.1f;

    private StandardMaterial3D _crystalMaterial;
    private bool _isEmpowered;
    private float _fireCooldown;

    private bool IsZooming => CanUseCombatInput && Input.IsActionPressed("alt_action");

    protected override float BaseFov => IsZooming ? ZoomFov : NormalFov;

    protected override bool IsInCombatAction =>
        CanUseCombatInput && (Input.IsActionPressed("attack") || Input.IsActionPressed("alt_action"));

    public override void _Ready()
    {
        base._Ready();

        // This Elementalist's own - the scene's material is shared by every instance.
        _crystalMaterial = new StandardMaterial3D { EmissionEnabled = true, EmissionEnergyMultiplier = CrystalGlowEnergy };
        Crystal.MaterialOverride = _crystalMaterial;
        UpdateCrystal();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        float tilt = SpringArm.Rotation.X - Mathf.DegToRad(StaffLeanDegrees);
        Weapon.Rotation = new Vector3(
            Mathf.Clamp(tilt, -Mathf.DegToRad(MaxStaffForwardDegrees), Mathf.DegToRad(MaxStaffBackDegrees)), 0f, 0f);
    }

    public void SetElement(Tag element)
    {
        Element = element;
        UpdateCrystal();
    }

    public void SetEmpowered(bool empowered)
    {
        _isEmpowered = empowered;
        UpdateCrystal();
    }

    private void UpdateCrystal()
    {
        if (_crystalMaterial == null)
        {
            return;
        }

        Color color = DamageTypeColors.Get(Element);
        _crystalMaterial.AlbedoColor = color;
        _crystalMaterial.Emission = color;
        Aura.SetElement(Element);
        Crystal.Scale = Vector3.One * (_isEmpowered ? EmpoweredCrystalScale : 1f);
        EmpoweredVisual.SetColor(color);
        EmpoweredVisual.SetShown(_isEmpowered);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsActive)
        {
            return;
        }

        if (UpdateDeath((float)delta))
        {
            return;
        }

        UpdateShieldRegen((float)delta);
        UpdateHealthRegen((float)delta);

        Vector2 inputDir = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        ApplyGroundMovement(delta, inputDir);
        UpdateZoom((float)delta);

        _fireCooldown -= (float)delta;

        if (CanUseWeaponInput && Input.IsActionPressed("attack") && _fireCooldown <= 0f)
        {
            Fire();
        }
    }

    private void UpdateZoom(float delta)
    {
        bool zooming = IsZooming;
        float weight = Mathf.Min(1f, delta * ZoomTransitionSpeed);

        SpringArm.SpringLength = Mathf.Lerp(SpringArm.SpringLength, zooming ? ZoomSpringLength : NormalSpringLength, weight);
        LookSensitivity = Mathf.Lerp(LookSensitivity, zooming ? ZoomSensitivityMultiplier : 1f, weight);
    }

    private void Fire()
    {
        bool empowered = Empower.IsActive;
        StaffAttack attack = AttackFor(Element, empowered);
        _fireCooldown = 1f / (AttackSpeed * attack.AttackSpeedMultiplier);
        ShotStats stats = empowered ? Empower.Spend(attack) : Swap.StatsFor(attack);

        if (attack.ImpactScene != null)
        {
            CallDown(attack, stats);
            return;
        }

        Vector3 origin = ShotOrigin();
        Vector3 direction = AimDirection(origin, attack.Range);

        if (attack.ShotScene == null)
        {
            StrikeInstantly(attack, stats, origin, direction);
            return;
        }

        LaunchShot(attack, origin, direction, stats.AreaScale,
            (enemy, push) => StrikeWithShot(enemy, attack, stats, push),
            landed => OpenWhirlpool(attack, stats, landed));
        Rpc(MethodName.ReceiveShot, (int)attack.Element, empowered, origin, direction, stats.AreaScale);
    }

    private StaffAttack AttackFor(Tag element, bool empowered)
    {
        foreach (StaffAttack attack in Attacks)
        {
            if (attack.Element == element)
            {
                return empowered ? attack.Empowered : attack;
            }
        }

        throw new System.InvalidOperationException($"The Elementalist has no staff attack for {element}.");
    }

    // The crystal, unless it's poking through a wall - then the body behind it.
    private Vector3 ShotOrigin() =>
        LineOfSight.IsClear(this, AimPoint, StaffTip.GlobalPosition) ? StaffTip.GlobalPosition : AimPoint;

    // Toward whatever the crosshair is on.
    private Vector3 AimDirection(Vector3 origin, float range)
    {
        Vector3 forward = -Camera.GlobalTransform.Basis.Z;
        Vector3 offset = CrosshairPoint(range) - origin;

        // A point level with the crystal or behind it has no sensible line to it.
        return offset.Dot(forward) > 0.5f ? offset.Normalized() : forward;
    }

    // What the crosshair is on, or the end of the range. The ray starts level with the player, so
    // something between them and the camera can't turn a shot backward.
    private Vector3 CrosshairPoint(float range)
    {
        Vector3 forward = -Camera.GlobalTransform.Basis.Z;
        Vector3 from = Camera.GlobalPosition + forward * SpringArm.GetHitLength();
        Vector3 end = from + forward * range;

        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(from, end, PhysicsLayers.Enemies | PhysicsLayers.World);
        Godot.Collections.Dictionary result = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return result.Count > 0 ? (Vector3)result["position"] : end;
    }

    private void CallDown(StaffAttack attack, ShotStats stats)
    {
        Vector3 aimed = CrosshairPoint(attack.Range) + Camera.GlobalTransform.Basis.Z * ImpactBackoff;
        Vector3 point = GeometryUtils.GroundBelow(this, aimed, GroundSearchDepth);
        float radius = attack.BurstRadius * stats.AreaScale;

        DropImpact(attack, point, GlobalPosition, radius, (enemy, push) => StrikeWithShot(enemy, attack, stats, push));
        Rpc(MethodName.ReceiveImpact, (int)attack.Element, point, GlobalPosition, radius);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveImpact(int element, Vector3 point, Vector3 from, float radius)
    {
        DropImpact(AttackFor((Tag)element, empowered: true), point, from, radius, null);
    }

    private static void DropImpact(StaffAttack attack, Vector3 point, Vector3 from, float radius,
        System.Action<Enemy, Vector3> onHit)
    {
        DelayedImpact impact = attack.ImpactScene.Instantiate<DelayedImpact>();
        LevelContext.Current.LevelRoot.AddChild(impact);
        impact.Initialize(point, from, radius, attack.ImpactDelay, onHit);
    }

    private static void LaunchShot(StaffAttack attack, Vector3 origin, Vector3 direction, float areaScale,
        System.Action<Enemy, Vector3> onHit, System.Action<Vector3> onLanded)
    {
        StaffShot shot = attack.ShotScene.Instantiate<StaffShot>();
        LevelContext.Current.LevelRoot.AddChild(shot);
        shot.Launch(attack, origin, direction, areaScale, onHit, onLanded);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveShot(int element, bool empowered, Vector3 origin, Vector3 direction, float areaScale)
    {
        LaunchShot(AttackFor((Tag)element, empowered), origin, direction, areaScale, null, null);
    }

    // On the ground under where the disc landed.
    private void OpenWhirlpool(StaffAttack attack, ShotStats stats, Vector3 landed)
    {
        // A shot can outlive the body that fired it.
        if (!IsInstanceValid(this))
        {
            return;
        }

        Vector3 from = landed + Vector3.Up * GroundSearchRise;
        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(from, from + Vector3.Down * GroundSearchDepth, PhysicsLayers.World);
        Godot.Collections.Dictionary ground = GetWorld3D().DirectSpaceState.IntersectRay(query);

        if (ground.Count == 0)
        {
            return;
        }

        Vector3 position = (Vector3)ground["position"];
        float radius = attack.BurstRadius * stats.AreaScale;
        Whirlpool whirlpool = AddWhirlpool(attack);
        whirlpool.Initialize(position, radius, stats.WhirlpoolDuration);
        whirlpool.OnHit = enemy => StrikeWithShot(enemy, attack, stats, Vector3.Up);
        Rpc(MethodName.ReceiveWhirlpool, (int)attack.Element, position, radius, stats.WhirlpoolDuration);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveWhirlpool(int element, Vector3 position, float radius, float duration)
    {
        AddWhirlpool(AttackFor((Tag)element, empowered: true)).InitializeCopy(position, radius, duration);
    }

    private static Whirlpool AddWhirlpool(StaffAttack attack)
    {
        Whirlpool whirlpool = attack.WhirlpoolScene.Instantiate<Whirlpool>();
        LevelContext.Current.LevelRoot.AddChild(whirlpool);
        return whirlpool;
    }

    private void StrikeInstantly(StaffAttack attack, ShotStats stats, Vector3 origin, Vector3 direction)
    {
        Vector3 end = origin + direction * attack.Range;
        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(origin, end, PhysicsLayers.Enemies | PhysicsLayers.World);
        Godot.Collections.Dictionary result = GetWorld3D().DirectSpaceState.IntersectRay(query);

        if (result.Count == 0)
        {
            Rpc(MethodName.PlayArcs, (int)attack.Element, stats.IsEmpowered, new[] { origin, end });
            return;
        }

        List<Vector3> points = new() { origin, (Vector3)result["position"] };
        HashSet<Enemy> struck = new();
        Enemy current = result["collider"].As<Node3D>() as Enemy;

        while (current != null)
        {
            struck.Add(current);

            // Found before the hit lands, while everything is still standing where it was.
            Enemy next = struck.Count < attack.MaxHits
                ? EnemyTargeting.FindRandom(current.GlobalPosition, attack.ChainRange * stats.AreaScale, struck, sightFrom: current.CenterMass)
                : null;

            StrikeWithShot(current, attack, stats, (points[^1] - points[^2]).Normalized());

            if (next != null)
            {
                points.Add(next.CenterMass);
            }

            current = next;
        }

        Rpc(MethodName.PlayArcs, (int)attack.Element, stats.IsEmpowered, points.ToArray());
    }

    // On every machine, this Elementalist's own included.
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void PlayArcs(int element, bool empowered, Vector3[] points)
    {
        PackedScene scene = AttackFor((Tag)element, empowered).ArcScene;

        for (int i = 1; i < points.Length; i++)
        {
            ArcVisual arc = scene.Instantiate<ArcVisual>();
            LevelContext.Current.LevelRoot.AddChild(arc);
            arc.Show(points[i - 1], points[i]);
        }
    }

    private void StrikeWithShot(Enemy enemy, StaffAttack attack, ShotStats stats, Vector3 push)
    {
        // A shot can outlive the body that fired it.
        if (IsInstanceValid(this))
        {
            Strike(enemy, attack.Element, stats.Damage, stats.AilmentDuration, push * attack.RagdollForce);
        }
    }

    // One hit of an element, rolled to crit, with its ailment.
    public void Strike(Enemy enemy, Tag element, float baseDamage, float ailmentDuration, Vector3 ragdollImpulse)
    {
        if (enemy.IsDead)
        {
            return;
        }

        DamagePacket rolled = RollAttackDamage(enemy, baseDamage);
        DamagePacket damage = new() { Source = rolled.Source, IsCrit = rolled.IsCrit };
        damage.AddElement(element, rolled.Total);

        enemy.TakeDamage(new Hit { Damage = damage, Attribution = HitAttribution, RagdollImpulse = ragdollImpulse });

        if (!enemy.IsDead)
        {
            ApplyAilment(enemy, damage, element, ailmentDuration);
        }
    }

    // Wind has none - its hits swirl.
    private void ApplyAilment(Enemy enemy, DamagePacket damage, Tag element, float duration)
    {
        switch (element)
        {
            case Tag.Fire:
                // BurnDamageFraction is over AilmentDuration, so a longer burn deals more in total
                // rather than the same amount more slowly.
                float burn = damage.FireDamage * BurnDamageFraction * duration / AilmentDuration;
                enemy.ApplyDebuff(new BurnAilment(burn, duration, HitAttribution));
                break;
            case Tag.Cold:
                enemy.ApplyDebuff(new ChillAilment(ChillPercent, duration));
                break;
            case Tag.Lightning:
                enemy.ApplyDebuff(new ShockAilment(ShockPercent, duration));
                break;
            case Tag.Water:
                enemy.ApplyDebuff(new DrenchedAilment(DrenchedCritChance, duration));
                break;
        }
    }
}
