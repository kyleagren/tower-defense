using Godot;
using System.Collections.Generic;

// A twister drawn as a stack of broken rings around a faint core. Each ring's middle sits off the axis
// it turns around, so it wobbles as it spins. wind_rings.gdshader does all the moving.
public partial class WindRings : MeshInstance3D
{
    [Export] public int RingCount { get; private set; } = 12;
    [Export] public float Height { get; private set; } = 4f;
    // Widths are in shares of the sweep's radius, which scales the whole mesh sideways.
    [Export] public float BottomRadius { get; private set; } = 0.5f;
    [Export] public float TopRadius { get; private set; } = 0.95f;
    // Above 1, it stays narrow for longer before flaring out.
    [Export] public float Flare { get; private set; } = 1.4f;
    // How much of each ring is drawn.
    [Export] public float Fill { get; private set; } = 0.55f;
    // How far a ring's middle sits from the axis, as a share of the ring's own radius.
    [Export] public float OffCenter { get; private set; } = 0.15f;
    [Export] public float BandHalfWidth { get; private set; } = 0.09f;
    // How far bands lean outward, so they show from above as well as from the side. High lies flat.
    [Export] public float BandLean { get; private set; } = 0.6f;
    // How much rings differ from each other.
    [Export] public float Variation { get; private set; } = 0.15f;
    // The most a ring tips, in radians.
    [Export] public float Tilt { get; private set; } = 0.12f;
    // Radians per second.
    [Export] public float BottomSpin { get; private set; } = 9f;
    [Export] public float TopSpin { get; private set; } = 5f;
    [Export] public float CoreOpacity { get; private set; } = 0.1f;

    private const int ArcSegments = 24;
    private const int CoreSides = 24;
    private const int CoreSlices = 6;
    // Against the rings around it.
    private const float CoreWidth = 0.8f;
    private const float TailOpacity = 0.35f;
    // The share of an arc its blunt front end takes up.
    private const float HeadLength = 0.15f;
    // Room for the sway and lean the shader adds.
    private const float BoundsMargin = 1f;
    private const float MaxTimeOffset = 100f;

    // One mesh per node of each scene, since every instance of a scene has the same shape.
    private static readonly Dictionary<string, ArrayMesh> _built = new();

    public override void _Ready()
    {
        string key = $"{Owner.SceneFilePath}:{Name}";

        if (!_built.TryGetValue(key, out ArrayMesh mesh))
        {
            mesh = Build();
            _built[key] = mesh;
        }

        Mesh = mesh;

        float reach = TopRadius + BoundsMargin;
        CustomAabb = new Aabb(new Vector3(-reach, -BoundsMargin, -reach), new Vector3(reach * 2f, Height + BoundsMargin * 2f, reach * 2f));

        // So two at once don't turn in step.
        SetInstanceShaderParameter("time_offset", GD.Randf() * MaxTimeOffset);
    }

    private ArrayMesh Build()
    {
        SurfaceTool surface = new();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        // First, so the rings draw over it.
        if (CoreOpacity > 0f)
        {
            AddCore(surface);
        }

        RandomNumberGenerator rng = new() { Seed = 1 };

        for (int i = 0; i < RingCount; i++)
        {
            AddRing(surface, (i + 0.5f) / RingCount, 1 + i % 2, rng);
        }

        return surface.Commit();
    }

    private float RadiusAt(float rise) => Mathf.Lerp(BottomRadius, TopRadius, Mathf.Pow(rise, Flare));

    private void AddCore(SurfaceTool surface)
    {
        for (int slice = 0; slice < CoreSlices; slice++)
        {
            float low = (float)slice / CoreSlices;
            float high = (float)(slice + 1) / CoreSlices;

            for (int side = 0; side < CoreSides; side++)
            {
                float from = Mathf.Tau * side / CoreSides;
                float to = Mathf.Tau * (side + 1) / CoreSides;

                AddQuad(surface, CorePoint(from, low), CorePoint(to, low), CorePoint(from, high), CorePoint(to, high));
            }
        }
    }

    // Fades out toward the top.
    private Point CorePoint(float angle, float rise) => new(
        Around(angle) * RadiusAt(rise) * CoreWidth + Vector3.Up * rise * Height,
        new Color(0f, 0f, 0f, CoreOpacity * (1f - rise * rise)),
        new Vector2(0f, rise));

    private void AddRing(SurfaceTool surface, float rise, int arcs, RandomNumberGenerator rng)
    {
        float radius = RadiusAt(rise) * Vary(rng);
        float spin = Mathf.Lerp(BottomSpin, TopSpin, rise) * Vary(rng);
        float halfWidth = BandHalfWidth * Vary(rng);
        float sweep = Mathf.Tau * Fill * Vary(rng) / arcs;
        float highlight = rng.Randf();
        float start = rng.RandfRange(0f, Mathf.Tau);
        Vector3 center = Around(rng.RandfRange(0f, Mathf.Tau)) * radius * OffCenter + Vector3.Up * rise * Height;
        Basis tilt = new(Around(rng.RandfRange(0f, Mathf.Tau)), rng.RandfRange(-Tilt, Tilt));

        for (int arc = 0; arc < arcs; arc++)
        {
            float arcStart = start + Mathf.Tau * arc / arcs;

            for (int i = 0; i < ArcSegments; i++)
            {
                float from = (float)i / ArcSegments;
                float to = (float)(i + 1) / ArcSegments;

                AddQuad(surface, ArcPoint(from, -1f), ArcPoint(to, -1f), ArcPoint(from, 1f), ArcPoint(to, 1f));
            }

            // Along runs from the thin tail to the blunt front, the way the ring turns.
            Point ArcPoint(float along, float edge)
            {
                Vector3 outward = Around(arcStart + sweep * along);
                Vector3 across = (Vector3.Up + outward * BandLean).Normalized();
                float taper = Mathf.Pow(along, 0.7f) * Mathf.Min(1f, (1f - along) / HeadLength);
                Vector3 position = center + tilt * (outward * radius + across * halfWidth * taper * edge);

                return new Point(position, new Color(highlight, 0f, 0f, Mathf.Lerp(TailOpacity, 1f, along)), new Vector2(spin, rise));
            }
        }
    }

    private static Vector3 Around(float angle) => new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

    private float Vary(RandomNumberGenerator rng) => rng.RandfRange(1f - Variation, 1f + Variation);

    private static void AddQuad(SurfaceTool surface, Point a, Point b, Point c, Point d)
    {
        AddPoint(surface, a);
        AddPoint(surface, b);
        AddPoint(surface, c);
        AddPoint(surface, c);
        AddPoint(surface, b);
        AddPoint(surface, d);
    }

    private static void AddPoint(SurfaceTool surface, Point point)
    {
        surface.SetColor(point.Color);
        surface.SetUV2(point.Motion);
        surface.AddVertex(point.Position);
    }

    // Color holds how light it is in red, and its opacity. Motion holds its spin, then how far up the
    // twister it is.
    private readonly record struct Point(Vector3 Position, Color Color, Vector2 Motion);
}
