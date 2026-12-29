using Godot;
using System.Collections.Generic;

// A field over every Ritual within its radius. Attacks still land, but each one spends a charge to
// strike the attacker and push every enemy inside out from the center. Lives under its Ritual on every machine, so it goes when the
// Ritual does; the host decides each retaliation and copies show it.
public partial class ForceField : Node3D
{
    private static readonly PackedScene _domeScene = GD.Load<PackedScene>("res://spells/visual_effects/force_field_dome.tscn");

    // A unit sphere, scaled to the radius.
    [Export] public MeshInstance3D Dome { get; private set; }
    // Holds one spark per charge, and turns.
    [Export] public Node3D Sparks { get; private set; }
    [Export] public Mesh SparkMesh { get; private set; }
    [Export] public PackedScene ArcScene { get; private set; }

    [Export] public float SparkOrbitRadius { get; private set; } = 0.9f;
    [Export] public float SparkOrbitSpeed { get; private set; } = 1.2f;
    [Export] public float RiseTime { get; private set; } = 0.4f;
    [Export] public float BurstTime { get; private set; } = 0.5f;
    // How much wider the dome gets as it bursts, as a share of its radius.
    [Export] public float BurstGrowth { get; private set; } = 0.12f;
    [Export] public float FlashInTime { get; private set; } = 0.08f;
    [Export] public float FlashOutTime { get; private set; } = 0.5f;

    // Attacks landing closer together than this push the crowd once between them.
    [Export] public float PushInterval { get; private set; } = 0.4f;
    // How far to either side each enemy's push can stray, so a pack fans out instead of landing in a heap.
    [Export] public float PushSpreadDegrees { get; private set; } = 10f;

    private readonly List<MeshInstance3D> _sparks = new();

    private LevelContext _level;
    private Ritual _caster;
    private float _radius;
    private int _maxCharges;
    private int _charges;

    // One attack can strike several Rituals in the same physics step but is answered once.
    private Enemy _lastAnswered;
    private ulong _lastAnsweredFrame;
    private float _sincePush = 100f;

    private float _risen;
    private float _shownCharge = 1f;
    private float _rippleAge = 100f;
    private float _flash;
    private bool _flashRising;
    private float _burst;
    private bool _collapsed;

    // The dome alone, for showing where a field would stand.
    public static MeshInstance3D BuildPreview(float radius)
    {
        MeshInstance3D dome = _domeScene.Instantiate<MeshInstance3D>();
        dome.Scale = Vector3.One * radius;
        return dome;
    }

    // On every machine.
    public static ForceField Raise(Ritual caster)
    {
        ForceField field = caster.ResolveWithOwner().ForceField.Scene.Instantiate<ForceField>();
        caster.AddChild(field);
        field.Initialize(caster);
        return field;
    }

    // Host only. However many fields cover the Ritual, only the nearest answers.
    public static void Retaliate(Ritual struck, Enemy attacker)
    {
        if (!IsInstanceValid(attacker) || attacker.IsDead)
        {
            return;
        }

        ForceField nearest = null;
        float bestDistance = float.MaxValue;

        foreach (ForceField field in LevelContext.Current.ForceFields.Active)
        {
            if (field.HasJustAnswered(attacker))
            {
                return;
            }

            float distance = field._caster.GlobalPosition.DistanceSquaredTo(struck.GlobalPosition);

            if (field.Covers(struck) && distance < bestDistance)
            {
                nearest = field;
                bestDistance = distance;
            }
        }

        nearest?.Answer(attacker);
    }

    private void Initialize(Ritual caster)
    {
        _level = LevelContext.Current;
        _caster = caster;
        _maxCharges = caster.ResolveWithOwner().ForceField.Charges;
        Sparks.GlobalPosition = caster.SpawnPoint.GlobalPosition;

        for (int i = 0; i < _maxCharges; i++)
        {
            float angle = Mathf.Tau * i / _maxCharges;
            MeshInstance3D spark = new MeshInstance3D
            {
                Mesh = SparkMesh,
                Position = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * SparkOrbitRadius,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            Sparks.AddChild(spark);
            _sparks.Add(spark);
        }

        Refill();
        UpdateLook();

        _level.ForceFields.Register(this);
        EventBus.Instance.GamePhaseChanged += OnGamePhaseChanged;
    }

    public override void _ExitTree()
    {
        _level.ForceFields.Unregister(this);
        EventBus.Instance.GamePhaseChanged -= OnGamePhaseChanged;
    }

    private void OnGamePhaseChanged(GamePhase phase)
    {
        if (phase == GamePhase.Build && !_collapsed)
        {
            Refill();
        }
    }

    private void Refill()
    {
        _radius = _caster.ResolveWithOwner().CoverageRadius;
        SetCharges(_maxCharges);
    }

    private void SetCharges(int charges)
    {
        _charges = charges;

        for (int i = 0; i < _sparks.Count; i++)
        {
            _sparks[i].Visible = i < charges;
        }
    }

    private bool Covers(Ritual ritual) =>
        !_collapsed && _caster.GlobalPosition.DistanceSquaredTo(ritual.GlobalPosition) <= _radius * _radius;

    private bool HasJustAnswered(Enemy attacker) =>
        _lastAnswered == attacker && _lastAnsweredFrame == Engine.GetPhysicsFrames();

    private void Answer(Enemy attacker)
    {
        _lastAnswered = attacker;
        _lastAnsweredFrame = Engine.GetPhysicsFrames();

        SpellCastContext context = _caster.ResolveWithOwner();
        Vector3 point = attacker.AimPoint;
        int chargesLeft = _charges - 1;
        ShowAnswer(point, chargesLeft);
        _level.SpellEffects.ShowFieldAnswer(_caster, point, chargesLeft);

        // Each retaliation is its own pulse, since one cast can stand for a whole wave.
        SpellHit spellHit = context.SpellHit with
        {
            ChosenTarget = attacker,
            ResonancePulse = new ResonancePulse { Origin = _caster.GlobalPosition, Caster = _caster }
        };

        attacker.TakeDamage(spellHit.CreateHit(context.Damage, Outward(attacker) * context.RagdollForce.Value));
        PushOut(attacker, context.ForceField.Knockback);
    }

    // The attacker always, wherever it struck from, and everything inside along with it.
    private void PushOut(Enemy attacker, float knockback)
    {
        attacker.ApplyKnockback(PushDirection(attacker) * knockback);

        if (_sincePush < PushInterval)
        {
            return;
        }

        _sincePush = 0f;

        foreach (Enemy enemy in _level.Enemies.Active)
        {
            if (enemy != attacker && !enemy.IsDead
                && _caster.GlobalPosition.DistanceSquaredTo(enemy.GlobalPosition) <= _radius * _radius)
            {
                enemy.ApplyKnockback(PushDirection(enemy) * knockback);
            }
        }
    }

    private Vector3 PushDirection(Enemy enemy)
    {
        float stray = Mathf.DegToRad((float)GD.RandRange(-PushSpreadDegrees, PushSpreadDegrees));
        return Outward(enemy).Rotated(Vector3.Up, stray);
    }

    private Vector3 Outward(Enemy enemy)
    {
        Vector3 away = enemy.GlobalPosition - _caster.GlobalPosition;
        away.Y = 0f;
        return away.LengthSquared() > 0.0001f ? away.Normalized() : enemy.GlobalBasis.Z;
    }

    // On every machine: fires the last spark at the attacker, and bursts once none are left.
    public void ShowAnswer(Vector3 point, int chargesLeft)
    {
        if (_collapsed)
        {
            return;
        }

        ArcVisual arc = ArcScene.Instantiate<ArcVisual>();
        _level.LevelRoot.AddChild(arc);
        arc.Show(_sparks[chargesLeft].GlobalPosition, point);

        SetCharges(chargesLeft);
        _rippleAge = 0f;
        _flashRising = true;

        if (chargesLeft <= 0)
        {
            Collapse();
        }
    }

    private void Collapse()
    {
        _collapsed = true;
        SetCharges(0);

        if (_caster.IsMultiplayerAuthority())
        {
            _caster.ConcludeOngoingEffect();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        _sincePush += (float)delta;

        if (!_collapsed && _caster.Health.IsBroken)
        {
            Collapse();
        }
    }

    public override void _Process(double delta)
    {
        float step = (float)delta;

        _risen = Mathf.MoveToward(_risen, 1f, step / RiseTime);
        _shownCharge = Mathf.MoveToward(_shownCharge, (float)_charges / _maxCharges, step * 2f);
        _rippleAge += step;
        Sparks.RotateY(SparkOrbitSpeed * step);

        _flash = Mathf.MoveToward(_flash, _flashRising ? 1f : 0f, step / (_flashRising ? FlashInTime : FlashOutTime));

        if (_flash >= 1f)
        {
            _flashRising = false;
        }

        if (_collapsed)
        {
            _burst += step / BurstTime;

            if (_burst >= 1f)
            {
                QueueFree();
                return;
            }
        }

        UpdateLook();
    }

    private void UpdateLook()
    {
        float rise = Mathf.Max(Mathf.SmoothStep(0f, 1f, _risen), 0.01f);
        Dome.Scale = Vector3.One * _radius * rise * (1f + BurstGrowth * _burst);
        Dome.SetInstanceShaderParameter("charge", _shownCharge);
        Dome.SetInstanceShaderParameter("ripple_age", _rippleAge);
        Dome.SetInstanceShaderParameter("flash", _flash);
        Dome.SetInstanceShaderParameter("burst", _burst);
    }
}
