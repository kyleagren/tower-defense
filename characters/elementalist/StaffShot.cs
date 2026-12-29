using Godot;
using System;
using System.Collections.Generic;

// One of the staff's shots in flight. Sweeps a box along each tick's travel, so a fast shot can't slip
// past a thin enemy between ticks. Only terrain stops it. Every machine flies its own; only the
// shooter's has an onHit, so only theirs deals damage.
public partial class StaffShot : Node3D
{
    // Turned about its own Y while flying. Null for a shot that doesn't spin.
    [Export] public Node3D Spinner { get; private set; }
    [Export] public float SpinDegreesPerSecond { get; private set; } = 1080f;

    private readonly HashSet<Enemy> _hits = new();
    private readonly BoxShape3D _sweepShape = new();

    private StaffAttack _attack;
    private Vector3 _direction;
    private float _rangeRemaining;
    private float _areaScale;
    private Action<Enemy, Vector3> _onHit;

    // Must already be in the tree. onHit gets each enemy and the direction it's pushed. areaScale
    // widens a burst, or the shot itself if it doesn't have one.
    public void Launch(StaffAttack attack, Vector3 from, Vector3 direction, float areaScale, Action<Enemy, Vector3> onHit)
    {
        _attack = attack;
        _direction = direction;
        _areaScale = areaScale;
        _rangeRemaining = attack.Range;
        _onHit = onHit;

        GlobalPosition = from;
        LookAt(from + direction, GeometryUtils.SafeUpFor(direction));

        if (attack.BurstRadius <= 0f)
        {
            Scale = new Vector3(areaScale, areaScale, 1f);
        }
    }

    public override void _Process(double delta)
    {
        Spinner?.RotateObjectLocal(Vector3.Up, Mathf.DegToRad(SpinDegreesPerSecond) * (float)delta);
    }

    public override void _PhysicsProcess(double delta)
    {
        float step = Mathf.Min(_attack.Speed * (float)delta, _rangeRemaining);
        Vector3 from = GlobalPosition;
        Vector3 next = from + _direction * step;

        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(from, next, PhysicsLayers.World);
        Godot.Collections.Dictionary wall = GetWorld3D().DirectSpaceState.IntersectRay(query);

        if (wall.Count > 0)
        {
            next = (Vector3)wall["position"];
        }

        foreach (Enemy enemy in EnemiesBetween(from, next))
        {
            if (_attack.BurstRadius > 0f)
            {
                float along = Mathf.Clamp((enemy.CenterMass - from).Dot(_direction), 0f, from.DistanceTo(next));
                Burst(from + _direction * along);
                return;
            }

            _hits.Add(enemy);
            _onHit?.Invoke(enemy, _direction);

            if (_hits.Count >= _attack.MaxHits)
            {
                QueueFree();
                return;
            }
        }

        if (wall.Count > 0)
        {
            if (_attack.BurstRadius > 0f)
            {
                Burst(next);
            }
            else
            {
                QueueFree();
            }

            return;
        }

        GlobalPosition = next;
        _rangeRemaining -= step;

        if (_rangeRemaining <= 0f)
        {
            QueueFree();
        }
    }

    // Nearest first, so a shot that can only hit so many hits the ones it reaches first.
    private List<Enemy> EnemiesBetween(Vector3 from, Vector3 to)
    {
        float widening = _attack.BurstRadius > 0f ? 1f : _areaScale;
        _sweepShape.Size = new Vector3(_attack.Width * widening, _attack.Height * widening, Mathf.Max(from.DistanceTo(to), 0.01f));

        List<Enemy> found = EnemiesTouching(_sweepShape, new Transform3D(GlobalBasis.Orthonormalized(), (from + to) / 2f));
        found.RemoveAll(_hits.Contains);
        found.Sort((a, b) => (a.GlobalPosition - from).Dot(_direction).CompareTo((b.GlobalPosition - from).Dot(_direction)));
        return found;
    }

    private void Burst(Vector3 center)
    {
        if (_attack.BurstScene != null)
        {
            ExplosionVisual visual = _attack.BurstScene.Instantiate<ExplosionVisual>();
            LevelContext.Current.LevelRoot.AddChild(visual);
            visual.Show(center, _attack.BurstRadius * _areaScale);
        }

        if (_onHit != null)
        {
            SphereShape3D sphere = new() { Radius = _attack.BurstRadius * _areaScale };

            foreach (Enemy enemy in EnemiesTouching(sphere, new Transform3D(Basis.Identity, center)))
            {
                _onHit(enemy, (enemy.CenterMass - center).Normalized());
            }
        }

        QueueFree();
    }

    private List<Enemy> EnemiesTouching(Shape3D shape, Transform3D transform)
    {
        PhysicsShapeQueryParameters3D query = new()
        {
            Shape = shape,
            Transform = transform,
            CollisionMask = PhysicsLayers.Enemies
        };

        List<Enemy> found = new();

        foreach (Godot.Collections.Dictionary result in GetWorld3D().DirectSpaceState.IntersectShape(query))
        {
            if (result["collider"].As<Node3D>() is Enemy enemy && !enemy.IsDead && !found.Contains(enemy))
            {
                found.Add(enemy);
            }
        }

        return found;
    }
}
