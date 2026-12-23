using Godot;
using System.Collections.Generic;

// Something that travels along the ground for a duration, following the terrain up and down, and
// hits each enemy it passes through, once or on an interval - Gust's twister. A wall, or a drop deeper
// than one step, ends it early. Every machine runs the same movement against the same terrain, so a
// copy follows the host's path without being told where it went.
public partial class GroundSweep : Node3D
{
    // Authored at unit radius, standing on the origin; scaled sideways to the sweep's radius.
    [Export] public Node3D Footprint { get; private set; }
    [Export] public float Height { get; private set; } = 1.8f;
    // The most it can climb or drop between frames and still count as following the ground.
    [Export] public float MaxStep { get; private set; } = 0.5f;
    // Takes on the infusion's color.
    [Export] public GeometryInstance3D Body { get; private set; }

    // Set by SpellEffects on the host's sweep and on each copy of it, so the two can be matched.
    public int ReplicaId { get; set; }

    private const int MaxResults = 64;

    // How long an element's color takes to climb from the ground to the top.
    private const float InfuseTime = 0.2f;

    // When each enemy can next be hit, against _elapsed.
    private readonly Dictionary<Enemy, float> _nextHitAt = new();
    private readonly PhysicsRayQueryParameters3D _ray = new() { CollisionMask = PhysicsLayers.World };
    private PhysicsShapeQueryParameters3D _query;
    private Vector3 _direction;
    private float _speed;
    private float _elapsed;
    private float _tickInterval;
    private DamagePacket _damage;
    private SpellHit _spellHit;
    private float _ragdollForce;
    private WindInfusion _infusion;
    private bool _isCopy;

    protected float Radius { get; private set; }
    protected float Remaining { get; private set; }

    // Called from the Ritual's physics step, so the first hit's space query is safe here.
    public void Initialize(Vector3 start, Vector3 direction, float radius, SpellCastContext context)
    {
        Place(start, direction, context.Sweep.Speed.Value, radius, context.Sweep.Duration.Value);

        _damage = context.Damage;
        _ragdollForce = context.RagdollForce.Value;
        _infusion = new WindInfusion(context.Infusion?.Share ?? 0f);
        _spellHit = context.SpellHit;
        _tickInterval = context.Sweep.TickInterval;
        _query = new PhysicsShapeQueryParameters3D
        {
            Shape = new CylinderShape3D { Radius = radius, Height = Height },
            CollisionMask = PhysicsLayers.Enemies
        };

        OnInitialized(context);
        HitWhatsInside();
    }

    // Another machine's view of a sweep the host sent: it travels the same path, never hitting.
    public void InitializeCopy(Vector3 start, Vector3 direction, float speed, float radius, float duration)
    {
        _isCopy = true;
        Place(start, direction, speed, radius, duration);
    }

    public override void _PhysicsProcess(double delta)
    {
        _elapsed += (float)delta;
        Remaining -= (float)delta;

        if (Remaining <= 0f || !TryStep(_speed * (float)delta))
        {
            OnEnded();
            QueueFree();
            return;
        }

        if (!_isCopy)
        {
            HitWhatsInside();
            OnMoved((float)delta);
        }
    }

    // The first two run on the host's sweep only.
    protected virtual void OnInitialized(SpellCastContext context)
    {
    }

    protected virtual void OnMoved(float delta)
    {
    }

    protected virtual void OnEnded()
    {
    }

    private void Place(Vector3 start, Vector3 direction, float speed, float radius, float duration)
    {
        GlobalPosition = start;
        // The visual leans along its path.
        GlobalBasis = Basis.LookingAt(direction, Vector3.Up);
        _direction = direction;
        _speed = speed;
        Radius = radius;
        Remaining = duration;
        Footprint.Scale = new Vector3(radius, 1f, radius);
    }

    // Moves along the ground, or reports that it can't: terrain in the way above step height, or no
    // ground within a step of where it would land.
    private bool TryStep(float distance)
    {
        PhysicsDirectSpaceState3D space = GetWorld3D().DirectSpaceState;
        Vector3 from = GlobalPosition;
        Vector3 to = from + _direction * distance;
        Vector3 wallCheck = Vector3.Up * (MaxStep + 0.1f);

        _ray.From = from + wallCheck;
        _ray.To = to + wallCheck;

        if (space.IntersectRay(_ray).Count > 0)
        {
            return false;
        }

        _ray.From = to + Vector3.Up * MaxStep;
        _ray.To = to + Vector3.Down * MaxStep;
        Godot.Collections.Dictionary ground = space.IntersectRay(_ray);

        if (ground.Count == 0)
        {
            return false;
        }

        GlobalPosition = (Vector3)ground["position"];
        return true;
    }

    private void HitWhatsInside()
    {
        _query.Transform = new Transform3D(Basis.Identity, GlobalPosition + Vector3.Up * Height / 2f);

        foreach (Godot.Collections.Dictionary result in GetWorld3D().DirectSpaceState.IntersectShape(_query, MaxResults))
        {
            // An enemy can report several shapes, and stays inside for many frames.
            if (result["collider"].As<Node3D>() is not Enemy enemy || enemy.IsDead
                || (_nextHitAt.TryGetValue(enemy, out float nextHitAt) && _elapsed < nextHitAt))
            {
                continue;
            }

            _nextHitAt[enemy] = _tickInterval > 0f ? _elapsed + _tickInterval : float.PositiveInfinity;

            // Read first, since the hit itself may change it.
            Tag? statusBefore = enemy.Status;
            enemy.TakeDamage(_spellHit.CreateHit(_infusion.Apply(_damage), _direction * _ragdollForce));

            if (_infusion.TryPickUp(statusBefore))
            {
                Infuse(_infusion.Element.Value);
                LevelContext.Current.SpellEffects.InfuseSweep(this, _infusion.Element.Value);
            }
        }
    }

    // On every machine: the host's sweep when it picks the element up, each copy when told.
    public void Infuse(Tag element)
    {
        Body.SetInstanceShaderParameter("infusion_color", DamageTypeColors.Get(element));
        Body.CreateTween().TweenMethod(Callable.From<float>(SetInfused), 0f, 1f, InfuseTime);
    }

    private void SetInfused(float amount)
    {
        Body.SetInstanceShaderParameter("infused", amount);
    }
}
