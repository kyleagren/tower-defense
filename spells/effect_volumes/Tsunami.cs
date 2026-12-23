using Godot;
using System.Collections.Generic;
using System.Linq;

// A wide wave made of strips side by side, each following the ground and crashing on its own, so
// terrain in the way of one side leaves the rest rolling. Light enemies ride the strip that caught
// them until it crashes. Its Radius is half its width.
public partial class Tsunami : GroundSweep
{
    [Export] public PackedScene StripScene { get; private set; }
    [Export] public float RiseTime { get; private set; } = 0.4f;
    // How far ahead of and behind the wave's center line it catches enemies.
    [Export] public float FrontDepth { get; private set; } = 0.8f;
    [Export] public float BackDepth { get; private set; } = 0.8f;
    // Riders are spread between the center line and this far ahead of it.
    [Export] public float RideDepth { get; private set; } = 0.7f;
    // Above MaxStep, so a step the wave climbs doesn't catch them.
    [Export] public float RideHeight { get; private set; } = 0.7f;
    [Export] public float BobHeight { get; private set; } = 0.1f;
    [Export] public float BobSpeed { get; private set; } = 7f;
    // How long an enemy takes to be picked up into place.
    [Export] public float CatchTime { get; private set; } = 0.25f;

    private const float StripWidth = 0.5f;

    // How far a rider can lag, snagged on a wall, before the wave leaves it behind.
    private const float SnagDistance = 1.5f;

    // Keeps the ailment from running out just before the wave lets go.
    private const float HoldMargin = 0.25f;

    // Scatters riders evenly over the ride depth without lining up.
    private const float RideStep = 0.618f;

    private class Strip
    {
        public TsunamiStrip Visual;
        public Vector3 Position;
    }

    private class Rider
    {
        public Enemy Enemy;
        public SweptAilment Hold;
        public Strip Strip;
        public Vector3 Target;
        // Sideways from the middle of its strip.
        public float Across;
        public float StartAhead;
        public float StartHeight;
        public float RideAhead;
        public float Phase;
        public float Caught;
    }

    private readonly List<Rider> _riders = new();
    // Left to right. Null where a strip never formed or has crashed.
    private Strip[] _strips;
    private float _stripWidth;
    private int _riderCount;
    private CarryCastData _carry;

    protected override void OnInitialized(SpellCastContext context)
    {
        _carry = context.Sweep.Carry;
    }

    // The strips form on the first step, since a copy is created outside the physics step, where the
    // ground can't be checked.
    protected override bool TryStep(float distance)
    {
        if (_strips == null)
        {
            Form();
        }

        Vector3 step = Direction * distance;
        GlobalPosition += step;
        bool rolling = false;

        for (int i = 0; i < _strips.Length; i++)
        {
            Strip strip = _strips[i];

            if (strip == null)
            {
                continue;
            }

            if (FindGround(strip.Position, step) is Vector3 ground)
            {
                strip.Position = ground;
                rolling = true;
            }
            else
            {
                Crash(i);
            }
        }

        UpdateVisuals();
        return rolling;
    }

    protected override IEnumerable<Enemy> EnemiesInside() =>
        LevelContext.Current.Enemies.Active.Where(enemy => StripUnder(enemy) != null).ToList();

    protected override void OnHit(Enemy enemy)
    {
        if (enemy.Mass > _carry.MaxMass)
        {
            enemy.ApplyDebuff(new WashedOverDebuff(_carry.HeavySlow, _carry.HeavySlowDuration));
            return;
        }

        SweptAilment hold = new(Remaining + HoldMargin, _carry.RecoveryDuration);

        if (!enemy.TryCarry(hold))
        {
            return;
        }

        Strip strip = StripUnder(enemy);
        Vector3 offset = enemy.GlobalPosition - strip.Position;

        _riders.Add(new Rider
        {
            Enemy = enemy,
            Hold = hold,
            Strip = strip,
            Target = enemy.GlobalPosition,
            Across = offset.Dot(GlobalBasis.X),
            StartAhead = offset.Dot(Direction),
            StartHeight = offset.Y,
            RideAhead = RideDepth * Mathf.PosMod(_riderCount * RideStep, 1f),
            Phase = _riderCount
        });

        _riderCount++;
    }

    protected override void OnMoved(float delta)
    {
        for (int i = _riders.Count - 1; i >= 0; i--)
        {
            Rider rider = _riders[i];

            if (!IsInstanceValid(rider.Enemy) || rider.Enemy.IsDead || !rider.Enemy.HasDebuff(DebuffType.Swept))
            {
                _riders.RemoveAt(i);
                continue;
            }

            if (rider.Enemy.GlobalPosition.DistanceTo(rider.Target) > SnagDistance)
            {
                rider.Hold.EndActive();
                _riders.RemoveAt(i);
                continue;
            }

            rider.Caught = Mathf.Min(1f, rider.Caught + delta / CatchTime);

            float ahead = Mathf.Lerp(rider.StartAhead, rider.RideAhead, rider.Caught);
            float bob = Mathf.Sin(Elapsed * BobSpeed + rider.Phase) * BobHeight;
            float height = Mathf.Lerp(rider.StartHeight, RideHeight + bob, rider.Caught);

            rider.Target = rider.Strip.Position + Direction * ahead + GlobalBasis.X * rider.Across + Vector3.Up * height;
            rider.Enemy.CarryTo(rider.Target, Direction * Speed);
        }
    }

    protected override void OnEnded()
    {
        for (int i = 0; i < (_strips?.Length ?? 0); i++)
        {
            if (_strips[i] != null)
            {
                Crash(i);
            }
        }
    }

    // Outward from the middle on each side, stopping where terrain gets in the way, so none of the
    // wave forms on the far side of a wall.
    private void Form()
    {
        int perSide = Mathf.Max(1, Mathf.RoundToInt(Radius / StripWidth));
        _stripWidth = Radius / perSide;
        _strips = new Strip[perSide * 2];

        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 from = GlobalPosition;

            for (int i = 0; i < perSide; i++)
            {
                float outward = i == 0 ? _stripWidth / 2f : _stripWidth;

                if (FindGround(from, GlobalBasis.X * side * outward) is not Vector3 ground)
                {
                    break;
                }

                int index = side > 0 ? perSide + i : perSide - 1 - i;
                TsunamiStrip visual = StripScene.Instantiate<TsunamiStrip>();
                AddChild(visual);
                visual.Form(index * _stripWidth, _stripWidth);
                _strips[index] = new Strip { Visual = visual, Position = ground };
                from = ground;
            }
        }
    }

    // Anyone riding it is let go with the wave's momentum.
    private void Crash(int index)
    {
        Strip strip = _strips[index];
        _strips[index] = null;
        strip.Visual.Crash();

        foreach (Rider rider in _riders)
        {
            if (rider.Strip == strip)
            {
                rider.Hold.EndActive();
            }
        }

        _riders.RemoveAll(rider => rider.Strip == strip);
    }

    private Strip StripUnder(Enemy enemy)
    {
        if (_strips == null)
        {
            return null;
        }

        Vector3 offset = enemy.GlobalPosition - GlobalPosition;
        float ahead = offset.Dot(Direction);
        int index = Mathf.FloorToInt((offset.Dot(GlobalBasis.X) + Radius) / _stripWidth);

        if (ahead < -BackDepth || ahead > FrontDepth || index < 0 || index >= _strips.Length)
        {
            return null;
        }

        Strip strip = _strips[index];
        return strip != null && Mathf.Abs(enemy.GlobalPosition.Y - strip.Position.Y) <= Height ? strip : null;
    }

    private void UpdateVisuals()
    {
        float rise = Mathf.Clamp(Elapsed / RiseTime, 0f, 1f);

        for (int i = 0; i < _strips.Length; i++)
        {
            Strip strip = _strips[i];

            if (strip == null)
            {
                continue;
            }

            Strip left = i > 0 ? _strips[i - 1] : null;
            Strip right = i < _strips.Length - 1 ? _strips[i + 1] : null;
            strip.Visual.GlobalPosition = strip.Position;
            strip.Visual.SetShape(rise, HalfwayTo(strip, left), HalfwayTo(strip, right), left == null, right == null);
        }
    }

    // How far a strip's edge rises or falls to meet its neighbor's on uneven ground.
    private static float HalfwayTo(Strip strip, Strip neighbor) =>
        neighbor == null ? 0f : (neighbor.Position.Y - strip.Position.Y) / 2f;
}
