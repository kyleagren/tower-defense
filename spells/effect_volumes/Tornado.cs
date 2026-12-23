using Godot;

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

    // The pull at its outer limit, as a share of its full speed.
    private const float OuterPullShare = 0.15f;

    // Kilograms. Anything heavier is dragged proportionally slower.
    private const float FullPullMass = 80f;

    private CarryCastData _carry;
    private EnemyCarrier _carrier;

    protected override void OnInitialized(SpellCastContext context)
    {
        _carry = context.Sweep.Carry;
        _carrier = new EnemyCarrier(_carry, OrbitSpeed, RiseTime, Radius,
            slot => (Radius * OrbitRadius, LowestHeight + slot * HeightStep));
    }

    protected override void OnMoved(float delta)
    {
        _carrier.Move(GlobalPosition, delta);
        DrawInNearby();
    }

    // While there's room, drags in whoever is near and lifts the ones that reach the center. Anyone
    // recovering from a lift is left alone, or they'd be dragged along behind it.
    private void DrawInNearby()
    {
        float reach = Radius * _carry.PullRadius;
        float column = Radius * _carry.LiftRadius;

        foreach (Enemy enemy in LevelContext.Current.Enemies.Active)
        {
            if (_carrier.IsFull)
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
            else
            {
                _carrier.TryPickUp(enemy, GlobalPosition, Remaining);
            }
        }
    }

    // Copies have no carrier.
    protected override void OnEnded()
    {
        _carrier?.ReleaseAll();
    }
}
