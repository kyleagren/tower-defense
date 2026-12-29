using Godot;
using System.Collections.Generic;

public partial class Elementalist : Sentinel
{
    // One per element.
    [Export] public Godot.Collections.Array<StaffAttack> Attacks { get; private set; } = new();
    [Export] public Node3D StaffTip { get; private set; }
    [Export] public MeshInstance3D Crystal { get; private set; }
    [Export] public ElementSwapAbility Swap { get; private set; }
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

    private StandardMaterial3D _crystalMaterial;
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
        SetElement(Element);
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

        if (_crystalMaterial != null)
        {
            Color color = DamageTypeColors.Get(element);
            _crystalMaterial.AlbedoColor = color;
            _crystalMaterial.Emission = color;
        }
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
            _fireCooldown = 1f / AttackSpeed;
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
        StaffAttack attack = AttackFor(Element);
        Vector3 origin = ShotOrigin();
        Vector3 direction = AimDirection(origin, attack.Range);

        if (attack.ShotScene == null)
        {
            StrikeInstantly(attack, origin, direction);
            return;
        }

        float areaScale = Swap.ShotAreaScale;
        LaunchShot(attack, origin, direction, areaScale, isCopy: false);
        Rpc(MethodName.ReceiveShot, (int)attack.Element, origin, direction, areaScale);
    }

    private StaffAttack AttackFor(Tag element)
    {
        foreach (StaffAttack attack in Attacks)
        {
            if (attack.Element == element)
            {
                return attack;
            }
        }

        throw new System.InvalidOperationException($"The Elementalist has no staff attack for {element}.");
    }

    // The crystal, unless it's poking through a wall - then the body behind it.
    private Vector3 ShotOrigin() =>
        LineOfSight.IsClear(this, AimPoint, StaffTip.GlobalPosition) ? StaffTip.GlobalPosition : AimPoint;

    // Toward whatever the crosshair is on. The ray starts level with the player, so something between
    // them and the camera can't turn a shot backward.
    private Vector3 AimDirection(Vector3 origin, float range)
    {
        Vector3 forward = -Camera.GlobalTransform.Basis.Z;
        Vector3 from = Camera.GlobalPosition + forward * SpringArm.GetHitLength();
        Vector3 end = from + forward * range;

        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(from, end, PhysicsLayers.Enemies | PhysicsLayers.World);
        Godot.Collections.Dictionary result = GetWorld3D().DirectSpaceState.IntersectRay(query);
        Vector3 offset = (result.Count > 0 ? (Vector3)result["position"] : end) - origin;

        // A point level with the crystal or behind it has no sensible line to it.
        return offset.Dot(forward) > 0.5f ? offset.Normalized() : forward;
    }

    private void LaunchShot(StaffAttack attack, Vector3 origin, Vector3 direction, float areaScale, bool isCopy)
    {
        StaffShot shot = attack.ShotScene.Instantiate<StaffShot>();
        LevelContext.Current.LevelRoot.AddChild(shot);
        shot.Launch(attack, origin, direction, areaScale, isCopy ? null : (enemy, push) => StrikeWithShot(enemy, attack, push));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveShot(int element, Vector3 origin, Vector3 direction, float areaScale)
    {
        LaunchShot(AttackFor((Tag)element), origin, direction, areaScale, isCopy: true);
    }

    private void StrikeInstantly(StaffAttack attack, Vector3 origin, Vector3 direction)
    {
        Vector3 end = origin + direction * attack.Range;
        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(origin, end, PhysicsLayers.Enemies | PhysicsLayers.World);
        Godot.Collections.Dictionary result = GetWorld3D().DirectSpaceState.IntersectRay(query);

        if (result.Count == 0)
        {
            Rpc(MethodName.PlayArcs, (int)attack.Element, new[] { origin, end });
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
                ? EnemyTargeting.FindRandom(current.GlobalPosition, attack.ChainRange * Swap.ShotAreaScale, struck, sightFrom: current.CenterMass)
                : null;

            StrikeWithShot(current, attack, (points[^1] - points[^2]).Normalized());

            if (next != null)
            {
                points.Add(next.CenterMass);
            }

            current = next;
        }

        Rpc(MethodName.PlayArcs, (int)attack.Element, points.ToArray());
    }

    // On every machine, this Elementalist's own included.
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void PlayArcs(int element, Vector3[] points)
    {
        PackedScene scene = AttackFor((Tag)element).ArcScene;

        for (int i = 1; i < points.Length; i++)
        {
            ArcVisual arc = scene.Instantiate<ArcVisual>();
            LevelContext.Current.LevelRoot.AddChild(arc);
            arc.Show(points[i - 1], points[i]);
        }
    }

    private void StrikeWithShot(Enemy enemy, StaffAttack attack, Vector3 push)
    {
        // A shot can outlive the body that fired it.
        if (IsInstanceValid(this))
        {
            Strike(enemy, attack.Element, AttackDamage * attack.DamageMultiplier, Swap.ShotDuration(AilmentDuration), push * attack.RagdollForce);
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
