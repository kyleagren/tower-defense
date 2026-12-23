using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Holds enemies aloft, circling a center, until told to let go. Host only; copies see the enemies'
// synced positions.
public class EnemyCarrier
{
    // How far past its limit an enemy can lag, snagged on a wall, before it falls out.
    private const float SnagDistance = 1.5f;

    // Keeps the ailment from running out just before the carrier lets go.
    private const float LiftMargin = 0.25f;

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
    private readonly CarryCastData _carry;
    private readonly float _orbitSpeed;
    private readonly float _riseTime;
    private readonly float _radius;
    private readonly Func<int, (float Distance, float Height)> _placeFor;

    // placeFor gives each slot's distance from the center and height above it.
    public EnemyCarrier(CarryCastData carry, float orbitSpeed, float riseTime, float radius, Func<int, (float Distance, float Height)> placeFor)
    {
        _carry = carry;
        _orbitSpeed = orbitSpeed;
        _riseTime = riseTime;
        _radius = radius;
        _placeFor = placeFor;
    }

    public bool IsFull => _carry.MaxEnemies > 0 && _passengers.Count >= _carry.MaxEnemies;

    public bool IsTooHeavy(Enemy enemy) => enemy.Mass > _carry.MaxMass;

    // Holds it for at most duration, if it can be lifted right now.
    public void TryPickUp(Enemy enemy, Vector3 center, float duration)
    {
        if (IsFull || IsTooHeavy(enemy) || enemy.HasDebuff(DebuffType.Lifted) || enemy.IsRecoveringFrom(DebuffType.Lifted))
        {
            return;
        }

        LiftedAilment lift = new(duration + LiftMargin, _carry.RecoveryDuration);

        if (!enemy.TryCarry(lift))
        {
            return;
        }

        Vector3 offset = enemy.GlobalPosition - center;
        float height = offset.Y;
        offset.Y = 0f;

        _passengers.Add(new Passenger
        {
            Enemy = enemy,
            Lift = lift,
            Slot = FirstFreeSlot(),
            Angle = Mathf.Atan2(offset.Z, offset.X),
            StartDistance = offset.Length(),
            StartHeight = height
        });
    }

    public void Move(Vector3 center, float delta)
    {
        for (int i = _passengers.Count - 1; i >= 0; i--)
        {
            Passenger passenger = _passengers[i];

            if (!GodotObject.IsInstanceValid(passenger.Enemy) || passenger.Enemy.IsDead || !passenger.Enemy.HasDebuff(DebuffType.Lifted))
            {
                _passengers.RemoveAt(i);
                continue;
            }

            Vector3 offset = passenger.Enemy.GlobalPosition - center;
            offset.Y = 0f;

            if (offset.Length() > _radius + SnagDistance)
            {
                passenger.Lift.EndActive();
                _passengers.RemoveAt(i);
                continue;
            }

            passenger.Angle += _orbitSpeed * delta;
            passenger.Rise = Mathf.Min(1f, passenger.Rise + delta / _riseTime);

            (float slotDistance, float slotHeight) = _placeFor(passenger.Slot);
            float distance = Mathf.Lerp(passenger.StartDistance, slotDistance, passenger.Rise);
            float height = Mathf.Lerp(passenger.StartHeight, slotHeight, passenger.Rise);
            Vector3 around = new Vector3(Mathf.Cos(passenger.Angle), 0f, Mathf.Sin(passenger.Angle)) * distance;
            passenger.Enemy.CarryTo(center + around + Vector3.Up * height);
        }
    }

    public void ReleaseAll()
    {
        foreach (Passenger passenger in _passengers)
        {
            passenger.Lift.EndActive();
        }

        _passengers.Clear();
    }

    private int FirstFreeSlot()
    {
        int slot = 0;

        while (_passengers.Any(passenger => passenger.Slot == slot))
        {
            slot++;
        }

        return slot;
    }
}
