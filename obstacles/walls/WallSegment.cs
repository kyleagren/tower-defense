using Godot;

public partial class WallSegment : StaticBody3D, IDamageable
{
    [Export] public MeshInstance3D BodyMesh { get; private set; }
    [Export] public CollisionShape3D BodyCollision { get; private set; }

    private LevelContext _level;
    private Wall _wall;
    private bool _isBroken;

    public bool IsDestroyed => _isBroken;
    public Wall Wall => _wall;
    public Vector3 AimPoint => BodyMesh.GlobalPosition;

    public override void _Ready()
    {
        _level = LevelContext.Current;
        _level.WallSegments.Register(this);
    }

    // Safety net for segments freed without breaking. Unregistering twice is a no-op, so the
    // Break() path unregistering first is unaffected.
    public override void _ExitTree()
    {
        _level.WallSegments.Unregister(this);
    }

    public void Initialize(Wall wall, float width, Mesh mesh, Material material)
    {
        _wall = wall;

        BodyMesh.Mesh = mesh;
        BodyMesh.MaterialOverride = material;
        // Standing on the ground, whatever the mesh's height.
        BodyMesh.Position = Vector3.Up * -mesh.GetAabb().Position.Y;

        // A fresh shape per segment: the one authored in wall_segment.tscn is shared by every
        // instance, so resizing it in place would resize every other segment already standing.
        BodyCollision.Shape = new BoxShape3D { Size = Wall.SegmentBoxSize(width) };
        BodyCollision.Position = Wall.SegmentBoxCenter(Vector3.Zero, width);
    }

    // Pushes the mesh up out of the ground, with a slight overshoot. Only the look - the collision is
    // there from the start.
    public void Rise(float duration, float delay)
    {
        Vector3 rest = BodyMesh.Position;
        BodyMesh.Position = rest + Vector3.Down * BodyMesh.Mesh.GetAabb().Size.Y;

        Tween tween = CreateTween();
        tween.TweenInterval(delay);
        tween.TweenProperty(BodyMesh, "position", rest, duration)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
    }

    public void TakeDamage(Hit hit)
    {
        if (_isBroken)
        {
            return;
        }

        // Hitting any one segment damages the whole wall's shared pool - segments break
        // together, not individually, once that pool is spent.
        _wall.TakeDamage(hit.Damage);
    }

    // What's left of a broken Earth Wall: still seen, but no longer solid, a target, or counted.
    public void Fade(float transparency)
    {
        if (_isBroken)
        {
            return;
        }

        _isBroken = true;
        _level.WallSegments.Unregister(this);
        BodyCollision.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
        BodyMesh.Transparency = transparency;
    }

    public void Break()
    {
        if (_isBroken)
        {
            return;
        }

        _isBroken = true;
        _level.WallSegments.Unregister(this);
        QueueFree();
    }
}
