using Godot;
using System.Collections.Generic;

// A line of segments standing between two points, and one entity for health and targeting: damage to
// any segment drains one shared pool, and every segment breaks together. Ice Wall and Earth Wall add
// their own rules on top and decide how their segments look.
public abstract partial class Wall : Node3D
{
    [Signal] public delegate void ExpiredEventHandler();
    [Signal] public delegate void DestroyedEventHandler();

    // How long a segment takes to rise out of the ground, and how far behind its neighbour each starts.
    private const float RiseTime = 0.3f;
    private const float RiseStagger = 0.03f;

    private readonly List<WallSegment> _segments = new();
    private Vector3 _start;
    private Vector3 _end;
    private float _currentHealth;

    public bool IsDestroyed => _currentHealth <= 0f;

    protected IReadOnlyList<WallSegment> Segments => _segments;

    // Attacked only by enemies whose path runs through it, never by ones that merely pass near.
    public virtual bool BreachOnly => false;

    // Whether a point lies under the wall's travel-cost footprint - false for a wall without one.
    public virtual bool FootprintContains(Vector3 point) => false;

    // The Ritual that raised it.
    protected Ritual Caster { get; private set; }

    protected abstract Material SegmentMaterial { get; }

    // Which physics layer its segments sit on: Obstacles blocks everyone.
    protected virtual uint SegmentLayer => PhysicsLayers.Obstacles;

    // Anything a kind of wall sets up beyond its segments and health.
    protected virtual void OnInitialized(Vector3 start, Vector3 end, WallCastData data)
    {
    }

    // The same numbers on every machine for a segment standing at this point - for anything about its
    // look that varies along the wall. salt keeps separate uses from drawing the same numbers.
    public static RandomNumberGenerator SeededAt(Vector3 groundPosition, int salt = 0) =>
        new() { Seed = (uint)GD.Hash(groundPosition.Snapped(Vector3.One * 0.01f)) + (uint)salt };

    // Anything about one segment's look beyond its mesh and material - a lean, a twist, details at its
    // foot. Looks only: collision, health and cost never change here.
    protected virtual void AddSegmentVisualDetails(WallSegment segment, float width, RandomNumberGenerator random)
    {
    }

    public void Initialize(Vector3 start, Vector3 end, WallCastData data, Ritual caster)
    {
        _start = start;
        _end = end;
        Caster = caster;

        int segmentCount = ComputeSegmentCount(start.DistanceTo(end), data.SegmentWidth, data.Contiguous);

        for (int i = 0; i < segmentCount; i++)
        {
            Vector3 ground = SegmentPosition(start, end, i, segmentCount);
            WallSegment segment = data.SegmentScene.Instantiate<WallSegment>();
            AddChild(segment);
            segment.CollisionLayer = SegmentLayer;
            segment.GlobalPosition = ground;
            segment.Initialize(this, data.SegmentWidth, data.SegmentMesh(data.SegmentWidth, ground), SegmentMaterial);
            AddSegmentVisualDetails(segment, data.SegmentWidth, SeededAt(ground, salt: 1));
            segment.Rise(RiseTime, i * RiseStagger);
            _segments.Add(segment);
        }

        // One entity healthwise: total HP is the sum of what each segment would have had on its
        // own, but damage anywhere drains one shared pool, and every segment breaks together.
        _currentHealth = data.SegmentHealth * PricedSegmentCount(segmentCount, data.Contiguous);

        OnInitialized(start, end, data);
    }

    // Also one entity for targeting: the point along the wall's own line nearest an arbitrary
    // position, so enemies converging on the wall each aim at their own nearest point instead of
    // all being sent to the same segment's center.
    public Vector3 ClosestPointOnWall(Vector3 fromPosition)
    {
        Vector3 wallVector = _end - _start;
        float lengthSquared = wallVector.LengthSquared();

        if (lengthSquared < 0.0001f)
        {
            return _start;
        }

        float t = Mathf.Clamp((fromPosition - _start).Dot(wallVector) / lengthSquared, 0f, 1f);
        return _start + wallVector * t;
    }

    public void TakeDamage(DamagePacket damage)
    {
        if (_currentHealth <= 0f)
        {
            return;
        }

        _currentHealth -= damage.Total;
        if (_currentHealth <= 0f)
        {
            EmitSignal(SignalName.Destroyed);
            Break();
        }
    }

    // Gone without being broken through - an Ice Wall running out of time.
    protected void Expire()
    {
        _currentHealth = 0f;
        EmitSignal(SignalName.Expired);
        Break();
    }

    public virtual void Break()
    {
        foreach (WallSegment segment in _segments)
        {
            if (IsInstanceValid(segment))
            {
                segment.Break();
            }
        }

        QueueFree();
    }

    // --- Shared segment layout ---
    //
    // Everything that has to agree on where a wall's segments sit goes through these: the real wall,
    // the placement ghosts and overlap checks, the reserved-footprint collision (WallFootprintMarker)
    // and the placement preview meshes. None re-derive the lerp, box size or vertical offset
    // themselves, so changing segment spacing is one edit rather than five that have to agree.

    // Adds a new segment as soon as the total empty space along the wall would reach one segment's
    // width. A contiguous wall has one more, so neighbours are never further apart than a width.
    public static int ComputeSegmentCount(float distance, float segmentWidth, bool contiguous)
    {
        int count = Mathf.CeilToInt(distance / segmentWidth) + (contiguous ? 1 : 0);
        return Mathf.Max(2, count);
    }

    // How many segments a wall is priced and given health for. A contiguous wall draws one more than
    // its spacing needs, purely so its columns meet - that one is free.
    public static int PricedSegmentCount(int segmentCount, bool contiguous) =>
        contiguous ? Mathf.Max(2, segmentCount - 1) : segmentCount;

    // The base cost covers the shortest possible wall - two segments, since it can't be any
    // shorter - and each segment past that adds its own cost.
    public static int ChargedSegmentCount(int segmentCount) => Mathf.Max(0, segmentCount - 2);

    // The ground point for segment `index`, with the first and last landing exactly on the wall's
    // two endpoints.
    public static Vector3 SegmentPosition(Vector3 start, Vector3 end, int index, int segmentCount)
    {
        float t = segmentCount > 1 ? (float)index / (segmentCount - 1) : 0f;
        return start.Lerp(end, t);
    }

    // Matches the collision box WallSegment.Initialize builds for a real segment, so a reserved
    // footprint or a placement overlap test occupies exactly the space the wall will.
    public static Vector3 SegmentBoxSize(float segmentWidth)
    {
        return new Vector3(segmentWidth, segmentWidth * 2f, segmentWidth);
    }

    // A segment's box is centered a full width above its ground point (its height is 2x width).
    public static Vector3 SegmentBoxCenter(Vector3 groundPosition, float segmentWidth)
    {
        return groundPosition + Vector3.Up * segmentWidth;
    }
}
