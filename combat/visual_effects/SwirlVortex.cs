using Godot;
using System.Collections.Generic;

// Where a Swirl burst went off: a handful of short curved strokes in the swirled element's color,
// scattered around the centre and all turning the same way, each drawn from end to end and then
// faded - wind whipping round in a small vortex. swirl_stroke.gdshader animates them all off one age.
public partial class SwirlVortex : MeshInstance3D
{
    [Export] public int StrokeCount { get; private set; } = 7;
    // How long one stroke takes to draw, end to end, and then again to fade.
    [Export] public float StrokeTime { get; private set; } = 0.15f;
    // Strokes start somewhere within this window, so they don't all draw in lockstep.
    [Export] public float Stagger { get; private set; } = 0.15f;

    // Each stroke's distance from the centre, as a share of the swirl's radius.
    private const float MinDistance = 0.35f;
    private const float MaxDistance = 0.9f;

    // A stroke is about as long as the arc it sits on, and half that wide to leave room for its bow.
    private const float LengthToDistance = 1.1f;
    private const float WidthToLength = 0.5f;

    // The highest a stroke sits on the dome, in degrees above the ground.
    private const float MaxElevationDegrees = 70f;

    // Up near the top, where the circles round the dome get small, strokes keep at least this share
    // of their distance as length.
    private const float MinLengthShare = 0.3f;

    private const float GroundOffset = 0.1f;
    private const int LayoutCount = 8;

    private static readonly StringName _ageParameter = "age";
    private static readonly StringName _colorParameter = "element_color";

    // Shared by every swirl; a random one at a random angle keeps them from looking alike.
    private static readonly List<ArrayMesh> _layouts = new();

    private float Lifetime => Stagger + StrokeTime * 2f;

    public void Show(Vector3 position, float radius, Color color)
    {
        while (_layouts.Count < LayoutCount)
        {
            _layouts.Add(BuildLayout());
        }

        Mesh = _layouts[GD.RandRange(0, LayoutCount - 1)];
        Basis turned = new(Vector3.Up, GD.Randf() * Mathf.Tau);
        GlobalTransform = new Transform3D(turned.Scaled(Vector3.One * radius), position + Vector3.Up * GroundOffset);
        SetInstanceShaderParameter(_colorParameter, color);
        SetAge(0f);

        Tween tween = CreateTween();
        tween.TweenMethod(Callable.From<float>(SetAge), 0f, 1f, Lifetime);
        tween.TweenCallback(Callable.From(QueueFree));
    }

    private void SetAge(float age) => SetInstanceShaderParameter(_ageParameter, age);

    // For a radius of 1.
    private ArrayMesh BuildLayout()
    {
        SurfaceTool surface = new();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        for (int i = 0; i < StrokeCount; i++)
        {
            AddStroke(surface);
        }

        return surface.Commit();
    }

    // Every stroke runs the same way round the vertical axis, on a card lying against a dome over the
    // centre, with its width running up the dome.
    private void AddStroke(SurfaceTool surface)
    {
        float angle = GD.Randf() * Mathf.Tau;
        float elevation = Mathf.DegToRad((float)GD.RandRange(0.0, MaxElevationDegrees));
        float distance = (float)GD.RandRange(MinDistance, MaxDistance);
        Vector3 outward = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

        Vector3 tangent = new(-outward.Z, 0f, outward.X);
        Vector3 radial = outward * Mathf.Cos(elevation) + Vector3.Up * Mathf.Sin(elevation);
        Vector3 upDome = Vector3.Up * Mathf.Cos(elevation) - outward * Mathf.Sin(elevation);
        float length = distance * Mathf.Max(Mathf.Cos(elevation), MinLengthShare) * LengthToDistance;

        // When it starts drawing, and how long it takes, in shares of the swirl's life.
        Vector2 timing = new Vector2(GD.Randf() * Stagger, StrokeTime) / Lifetime;

        AddCorner(0f, 0f);
        AddCorner(1f, 0f);
        AddCorner(0f, 1f);
        AddCorner(0f, 1f);
        AddCorner(1f, 0f);
        AddCorner(1f, 1f);

        void AddCorner(float along, float across)
        {
            surface.SetUV(new Vector2(along, across));
            surface.SetUV2(timing);
            surface.AddVertex(radial * distance + tangent * length * (along - 0.5f) + upDome * length * WidthToLength * (across - 0.5f));
        }
    }
}
