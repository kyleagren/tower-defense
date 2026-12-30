using Godot;
using System;

// The empowered water disc's whirlpool. Hits everything inside each tick and drags it toward the middle
// while it walks. The shooter's machine deals the hits; the host's does the dragging, as it moves the
// enemies.
public partial class Whirlpool : EffectVolume
{
    [Export] public GpuParticles3D Motes { get; private set; }
    // Meters per second.
    [Export] public float PullSpeed { get; private set; } = 1.5f;

    // Kilograms. Anything heavier is dragged proportionally slower.
    private const float FullPullMass = 80f;
    // Closer than this, an enemy has arrived.
    private const float ArrivalRadius = 0.5f;

    // Null on other machines' copies.
    public Action<Enemy> OnHit { get; set; }

    private float _radius;

    public override void Initialize(Vector3 position, float radius, float duration)
    {
        base.Initialize(position, radius, duration);
        _radius = radius;
        InwardMotes.Size(Motes, radius);
    }

    protected override void OnTick(Enemy enemy)
    {
        OnHit?.Invoke(enemy);
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);

        if (!NetworkSession.Instance.IsHost)
        {
            return;
        }

        foreach (Enemy enemy in EnemyTargeting.FindAllWithinFlat(GlobalPosition, _radius))
        {
            Vector3 offset = GlobalPosition - enemy.GlobalPosition;

            if (Mathf.Abs(offset.Y) > Height / 2f)
            {
                continue;
            }

            offset.Y = 0f;

            if (offset.Length() > ArrivalRadius)
            {
                enemy.Drag(offset.Normalized() * PullSpeed * Mathf.Min(1f, FullPullMass / enemy.Mass));
            }
        }
    }
}
