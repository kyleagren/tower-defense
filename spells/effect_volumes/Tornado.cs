using Godot;
using System.Collections.Generic;
using System.Linq;

// A sweep that draws enemies in to its center, lifts the ones that reach it and carries them, circling
// inside it, until it ends. Only the host's moves anyone; copies see the enemies' synced positions.
public partial class Tornado : GroundSweep
{
    // Radians per second.
    [Export] public float OrbitSpeed { get; private set; } = 4f;
    // Of the sweep's radius.
    [Export] public float OrbitRadius { get; private set; } = 0.45f;
    [Export] public float LowestHeight { get; private set; } = 0.8f;
    [Export] public float HeightStep { get; private set; } = 0.35f;
    // How long an enemy takes to spiral up into place.
    [Export] public float RiseTime { get; private set; } = 0.5f;

    // How far past the edge an enemy can lag, snagged on a wall, before it falls out.
    private const float SnagDistance = 1.5f;

    // Keeps the ailment from running out just before the sweep lets go.
    private const float LiftMargin = 0.25f;

    // The pull at its outer limit, as a share of its full speed.
    private const float OuterPullShare = 0.15f;

    // Kilograms. Anything heavier is dragged proportionally slower.
    private const float FullPullMass = 80f;

    private class Passenger
    {
        public Enemy Enemy;
        public LiftedAilment Lift;
        public int Slot;
        public float Angle;
        public float StartDistance;
        public float StartHeight;
        public float Rise;
    }

    private readonly List<Passenger> _passengers = new();
    private CarryCastData _carry;

    protected override void OnInitialized(SpellCastContext context)
    {
        _carry = context.Sweep.Carry;
    }

    protected override void OnMoved(float delta)
    {
        CarryPassengers(delta);
        DrawInNearby();
    }

    private void CarryPassengers(float delta)
    {
        for (int i = _passengers.Count - 1; i >= 0; i--)
        {
            Passenger passenger = _passengers[i];

            if (!IsInstanceValid(passenger.Enemy) || passenger.Enemy.IsDead || !passenger.Enemy.HasDebuff(DebuffType.Lifted))
            {
                _passengers.RemoveAt(i);
                continue;
            }

            Vector3 offset = passenger.Enemy.GlobalPosition - GlobalPosition;
            offset.Y = 0f;

            if (offset.Length() > Radius + SnagDistance)
            {
                passenger.Lift.EndActive();
                _passengers.RemoveAt(i);
                continue;
            }

            passenger.Angle += OrbitSpeed * delta;
            passenger.Rise = Mathf.Min(1f, passenger.Rise + delta / RiseTime);

            float distance = Mathf.Lerp(passenger.StartDistance, Radius * OrbitRadius, passenger.Rise);
            float height = Mathf.Lerp(passenger.StartHeight, LowestHeight + passenger.Slot * HeightStep, passenger.Rise);
            Vector3 around = new Vector3(Mathf.Cos(passenger.Angle), 0f, Mathf.Sin(passenger.Angle)) * distance;
            passenger.Enemy.CarryTo(GlobalPosition + around + Vector3.Up * height);
        }
    }

    // While there's room, drags in whoever is near and lifts the ones that reach the center. Anyone
    // recovering from a lift is left alone, or they'd be dragged along behind it.
    private void DrawInNearby()
    {
        if (_carry == null)
        {
            return;
        }

        float reach = Radius * _carry.PullRadius;
        float column = Radius * _carry.LiftRadius;

        foreach (Enemy enemy in LevelContext.Current.Enemies.Active)
        {
            if (_passengers.Count >= _carry.MaxEnemies)
            {
                return;
            }

            Vector3 offset = enemy.GlobalPosition - GlobalPosition;
            float height = offset.Y;
            offset.Y = 0f;
            float distance = offset.Length();

            if (distance >= reach || Mathf.Abs(height) > Height
                || enemy.HasDebuff(DebuffType.Lifted) || enemy.IsRecoveringFrom(DebuffType.Lifted))
            {
                continue;
            }

            if (distance > column)
            {
                float closeness = Mathf.InverseLerp(reach, column, distance);
                float speed = _carry.PullSpeed * Mathf.Lerp(OuterPullShare, 1f, closeness);
                enemy.Drag(-offset / distance * speed * Mathf.Min(1f, FullPullMass / enemy.Mass));
            }
            else if (enemy.Mass <= _carry.MaxMass)
            {
                PickUp(enemy, offset, height);
            }
        }
    }

    private void PickUp(Enemy enemy, Vector3 offset, float height)
    {
        LiftedAilment lift = new(Remaining + LiftMargin, _carry.RecoveryDuration);

        if (!enemy.TryLift(lift))
        {
            return;
        }

        _passengers.Add(new Passenger
        {
            Enemy = enemy,
            Lift = lift,
            Slot = Enumerable.Range(0, _carry.MaxEnemies).First(i => _passengers.All(passenger => passenger.Slot != i)),
            Angle = Mathf.Atan2(offset.Z, offset.X),
            StartDistance = offset.Length(),
            StartHeight = height
        });
    }

    protected override void OnEnded()
    {
        foreach (Passenger passenger in _passengers)
        {
            passenger.Lift.EndActive();
        }

        _passengers.Clear();
    }
}
