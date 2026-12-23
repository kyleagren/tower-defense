using Godot;

// A stream of fire that burns for a while, turning slowly toward its target and hitting everything
// in it on a steady tick. Lives under its Ritual's spawn point on every machine, so it goes when the
// Ritual does. The host picks the target and deals the damage; copies turn toward the aim it sends.
public partial class Flame : Node3D
{
    // How often the host sends its aim.
    private const float AimSendInterval = 0.1f;

    // Absorbs float error, so a duration that is an exact multiple of the interval keeps its last tick.
    private const float TickCountEpsilon = 0.001f;

    // Scaled to the flame's half-width and length; runs from the origin down -Z.
    [Export] public Node3D Footprint { get; private set; }
    [Export] public GeometryInstance3D[] Shells { get; private set; } = [];
    [Export] public GpuParticles3D[] Particles { get; private set; } = [];
    // Kept at the flame's far end.
    [Export] public Node3D Tip { get; private set; }
    [Export] public OmniLight3D Glow { get; private set; }

    [Export] public float SurgeTime { get; private set; } = 0.3f;
    [Export] public float FadeTime { get; private set; } = 0.4f;
    // How long it stays after stopping, for the last embers and smoke to finish.
    [Export] public float Linger { get; private set; } = 1.2f;

    private Ritual _caster;
    private bool _isHost;
    private bool _tracks;
    private DamagePacket _damage;
    private SpellHit _spellHit;
    private float _ragdollForce;

    private float _range;
    private float _halfWidth;
    private float _length;
    private float _duration;
    private float _tickInterval;
    private float _turnSpeed;
    private int _tickCount;
    private int _ticksFired;

    private Enemy _target;
    private float _yaw;
    private float _pitch;
    private float _targetYaw;
    private float _targetPitch;

    private float _elapsed;
    private float _nextAimSend;
    private float _timeSinceStopped;
    private bool _stopped;
    private float _glowEnergy;

    // On every machine: each one's Ritual resolves the same spell, runes and gear.
    public void Initialize(SpellCastContext context, Vector3 direction, Ritual caster)
    {
        FlameCastData data = context.Flame;

        _caster = caster;
        _isHost = caster.IsMultiplayerAuthority();
        _tracks = context.FixedAim == null;
        _damage = context.Damage;
        _spellHit = context.SpellHit;
        _ragdollForce = context.RagdollForce.Value;

        _range = context.Range.Value;
        _halfWidth = data.HalfWidth * (context.Area?.Multiplier.Value ?? 1f);
        _duration = data.Duration.Value;
        _tickInterval = data.TickInterval;
        _tickCount = Mathf.FloorToInt(_duration / _tickInterval + TickCountEpsilon);
        _turnSpeed = Mathf.DegToRad(data.TurnDegreesPerSecond);

        _target = caster.CurrentTarget;
        AimAlong(direction);
        _yaw = _targetYaw;
        _pitch = _targetPitch;

        _glowEnergy = Glow.LightEnergy;
        Glow.LightEnergy = 0f;
    }

    // A copy's word from the host on where to turn.
    public void ReceiveAim(float yaw, float pitch)
    {
        _targetYaw = yaw;
        _targetPitch = pitch;
    }

    public override void _PhysicsProcess(double delta)
    {
        float step = (float)delta;
        _elapsed += step;

        if (_stopped)
        {
            _timeSinceStopped += step;

            if (_timeSinceStopped >= Linger)
            {
                QueueFree();
                return;
            }
        }
        else if (_caster.Health.IsBroken)
        {
            Stop();
        }
        else
        {
            if (_isHost && _tracks)
            {
                FollowTarget();
            }

            _yaw = Mathf.RotateToward(_yaw, _targetYaw, _turnSpeed * step);
            _pitch = Mathf.RotateToward(_pitch, _targetPitch, _turnSpeed * step);
        }

        Place();

        if (!_stopped)
        {
            while (_isHost && _ticksFired < _tickCount && _elapsed >= (_ticksFired + 1) * _tickInterval)
            {
                _ticksFired++;
                Tick();
            }

            if (_elapsed >= _duration)
            {
                Stop();
            }
        }

        UpdateLook();
    }

    // Keeps its target until it dies or can't be reached, then takes whichever its Ritual has picked.
    private void FollowTarget()
    {
        if (!CanReach(_target))
        {
            _target = _caster.CurrentTarget;
        }

        if (_target != null)
        {
            AimAlong((_target.AimPoint - GlobalPosition).Normalized());
        }

        if (_elapsed >= _nextAimSend)
        {
            _nextAimSend = _elapsed + AimSendInterval;
            LevelContext.Current.SpellEffects.AimFlame(_caster, _targetYaw, _targetPitch);
        }
    }

    private bool CanReach(Enemy enemy) =>
        enemy != null && IsInstanceValid(enemy) && !enemy.IsDead
        && GeometryUtils.RangeDistanceSquared(_caster.GlobalPosition, enemy.GlobalPosition) <= _range * _range
        && LineOfSight.IsClear(this, GlobalPosition, enemy.AimPoint);

    // A direction almost straight up or down has no heading, so the last aim stands.
    private void AimAlong(Vector3 direction)
    {
        if (Mathf.Abs(direction.Y) > 0.999f)
        {
            return;
        }

        _targetYaw = Mathf.Atan2(-direction.X, -direction.Z);
        _targetPitch = Mathf.Asin(direction.Y);
    }

    private void Place()
    {
        GlobalBasis = Basis.FromEuler(new Vector3(_pitch, _yaw, 0f));
        _length = BeamShape.LengthToTerrain(this, GlobalPosition, -GlobalBasis.Z, _range);

        Footprint.Scale = new Vector3(_halfWidth, _halfWidth, _length);
        Tip.Position = Vector3.Forward * _length;
        Glow.Position = Vector3.Forward * _length * 0.6f;
    }

    private void Tick()
    {
        Vector3 forward = -GlobalBasis.Z;
        SpellHit spellHit = _spellHit with { ChosenTarget = _target };

        foreach (Enemy enemy in BeamShape.EnemiesInside(this, GlobalPosition, forward, _length, _halfWidth))
        {
            enemy.TakeDamage(spellHit.CreateHit(_damage, forward * _ragdollForce));
        }
    }

    private void Stop()
    {
        _stopped = true;

        foreach (GpuParticles3D particles in Particles)
        {
            particles.Emitting = false;
        }

        if (_isHost)
        {
            _caster.ConcludeOngoingEffect();
        }
    }

    private void UpdateLook()
    {
        float front = Mathf.Min(_elapsed / SurgeTime, 1f);
        float tail = Mathf.Min(_timeSinceStopped / FadeTime, 1f);

        foreach (GeometryInstance3D shell in Shells)
        {
            shell.SetInstanceShaderParameter("flame_length", _length);
            shell.SetInstanceShaderParameter("front", front);
            shell.SetInstanceShaderParameter("tail", tail);
        }

        float flicker = 0.85f + 0.1f * Mathf.Sin(_elapsed * 23f) + 0.05f * Mathf.Sin(_elapsed * 41f);
        Glow.LightEnergy = _glowEnergy * front * (1f - tail) * flicker;
    }
}
