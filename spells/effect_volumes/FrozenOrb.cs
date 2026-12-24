using Godot;
using System.Linq;

// A sweep that races out, then settles: it slows to a crawl and pulses until its time runs out, and
// shatters. Terrain in its way holds it in place rather than ending it. The host decides when it
// settles; every machine then moves it and times its pulses alike.
public partial class FrozenOrb : GroundSweep
{
    // Holds everything that shows, so a copy can be eased onto the host's path.
    [Export] public Node3D Visual { get; private set; }
    [Export] public Node3D Ball { get; private set; }
    [Export] public PackedScene PulseScene { get; private set; }
    [Export] public PackedScene ShatterScene { get; private set; }

    [Export] public float PulseInterval { get; private set; } = 0.5f;
    // Its speed once settled, as a share of the speed it set out at.
    [Export] public float CrawlShare { get; private set; } = 0.2f;
    [Export] public float SlowTime { get; private set; } = 0.35f;
    // How near an enemy settles it, as a share of its radius.
    [Export] public float ContactShare { get; private set; } = 0.6f;
    // Keeps the ball from sinking into terrain ahead of it.
    [Export] public float BallRadius { get; private set; } = 0.5f;
    [Export] public float BallHeight { get; private set; } = 0.75f;

    // Radians per second.
    [Export] public float SpinSpeed { get; private set; } = 3f;
    [Export] public float FinalSpinSpeed { get; private set; } = 16f;
    // How long before it shatters the spin starts to build.
    [Export] public float WindUpTime { get; private set; } = 0.7f;
    // How tightly the swirl is wound around the ball while it isn't pulsing, as a share of its radius.
    [Export] public float ClosedShare { get; private set; } = 0.35f;
    // How long the swirl takes to open, and to draw back in before it shatters.
    [Export] public float OpenTime { get; private set; } = 0.25f;

    private const float CatchUpTime = 0.25f;
    private const float PulseSwell = 1.25f;

    private float _range;
    private float _shatterMultiplier;
    private bool _settled;
    private bool _blocked;
    private float _settledAt;
    private float _nextPulseAt;
    // How far out the swirl reaches, as a share of the radius.
    private float _open;

    protected override void OnInitialized(SpellCastContext context)
    {
        _range = context.Range.Value;
        _shatterMultiplier = context.Sweep.FinalHitMultiplier;
    }

    // On every machine: the host's orb where it is, each copy where the host's was.
    public void SettleAt(Vector3 position)
    {
        Vector3 drift = GlobalPosition - position;
        GlobalPosition = position;
        _settled = true;
        _settledAt = Elapsed;
        _nextPulseAt = Elapsed;

        if (!drift.IsZeroApprox())
        {
            Visual.GlobalPosition += drift;
            CreateTween().TweenProperty(Visual, "position", Vector3.Zero, CatchUpTime);
        }
    }

    public override void _Process(double delta)
    {
        float windUp = Mathf.Clamp(1f - Remaining / WindUpTime, 0f, 1f);
        // The way the swirl around it turns.
        Ball.RotateY(-Mathf.Lerp(SpinSpeed, FinalSpinSpeed, windUp) * (float)delta);

        float target = _settled && Remaining > OpenTime ? 1f : ClosedShare;
        _open = Mathf.MoveToward(_open, target, (1f - ClosedShare) / OpenTime * (float)delta);
        Footprint.Scale = new Vector3(Radius * _open, 1f, Radius * _open);
    }

    // Always true: being blocked only holds it where it is.
    protected override bool TryStep(float distance)
    {
        float slowed = _settled ? Mathf.Clamp((Elapsed - _settledAt) / SlowTime, 0f, 1f) : 0f;
        _blocked = !HasRoomAhead() || !base.TryStep(distance * Mathf.Lerp(1f, CrawlShare, slowed));

        // None so close to the end that it would land on top of the shatter.
        if (_settled && Elapsed >= _nextPulseAt && Remaining > PulseInterval / 2f)
        {
            _nextPulseAt += PulseInterval;
            Pulse(PulseScene, 1f);
            SwellBall();
        }

        return true;
    }

    // It hits only on its pulses; in between, this watches for a reason to settle.
    protected override void HitEnemies()
    {
        if (_settled || (!_blocked && Speed * Elapsed < _range && !IsTouchingEnemy()))
        {
            return;
        }

        SettleAt(GlobalPosition);
        LevelContext.Current.SpellEffects.SettleSweep(this, GlobalPosition);
    }

    protected override void OnEnded()
    {
        Pulse(ShatterScene, _shatterMultiplier);
    }

    private bool HasRoomAhead()
    {
        Vector3 center = GlobalPosition + Vector3.Up * BallHeight;
        return LineOfSight.IsClear(this, center, center + Direction * BallRadius);
    }

    private bool IsTouchingEnemy()
    {
        float reach = Radius * ContactShare;

        return LevelContext.Current.Enemies.Active.Any(enemy => !enemy.IsDead
            && GeometryUtils.FlatDistanceSquared(enemy.GlobalPosition, GlobalPosition) <= reach * reach
            && Mathf.Abs(enemy.GlobalPosition.Y - GlobalPosition.Y) <= Height);
    }

    // Shown on every machine; only the host's hits.
    private void Pulse(PackedScene scene, float damageMultiplier)
    {
        FrostPulse visual = scene.Instantiate<FrostPulse>();
        LevelContext.Current.LevelRoot.AddChild(visual);
        visual.Show(GlobalPosition, Radius);

        if (IsCopy)
        {
            return;
        }

        foreach (Enemy enemy in EnemiesInside().Distinct().ToList())
        {
            if (!enemy.IsDead)
            {
                Hit(enemy, damageMultiplier);
            }
        }
    }

    private void SwellBall()
    {
        Ball.Scale = Vector3.One * PulseSwell;
        CreateTween().TweenProperty(Ball, "scale", Vector3.One, PulseInterval * 0.8f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }
}
