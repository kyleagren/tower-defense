using Godot;

// Earth Wall's own: it stands until broken through, lays a travel cost under its footprint so enemies
// route around it, and only enemies whose path runs through it attack it. Its segments are rough stone
// columns - five or six sided, slightly tapered, overlapping, each a little taller or shorter than its
// neighbours, twisted and leaning a little - rising out of the ground with rubble at their feet.
// Broken through, it sinks a little, darkens and stands as a translucent shell until the next Build.
public partial class EarthWall : Wall
{
    private const float HeightVariation = 0.08f;
    private const float TopRadiusFraction = 0.85f;
    private const float MinLeanDegrees = 2f;
    private const float MaxLeanDegrees = 4f;
    private const float BrightnessVariation = 0.05f;
    private const float ShellSink = 0.25f;
    private const float ShellSinkTime = 0.4f;

    // Drawn wider than their spacing, so neighbours overlap. Only the look - collision, segment count
    // and health stay as the spacing sets them.
    private const float ColumnOverlap = 1.3f;

    private const float ShellTransparency = 0.75f;

    private static readonly ShaderMaterial _material = CreateMaterial();

    private CostedNavigationRegion _navigation;
    private NavCostZone _navZone;

    public override bool BreachOnly => true;

    public override bool FootprintContains(Vector3 point) => _navZone != null && _navZone.Contains(point);

    protected override Material SegmentMaterial => _material;

    protected override uint SegmentLayer => PhysicsLayers.EnemyBarrier;

    private static ShaderMaterial CreateMaterial()
    {
        ShaderMaterial material = new() { Shader = GD.Load<Shader>("res://obstacles/walls/earth_wall.gdshader") };
        material.SetShaderParameter("base_color", DamageTypeColors.Get(null));
        return material;
    }

    // Seeded by where the column stands, so every machine raises the very same ones.
    public static Mesh SegmentMesh(float width, Vector3 groundPosition)
    {
        RandomNumberGenerator random = SeededAt(groundPosition);

        return new CylinderMesh
        {
            TopRadius = width / 2f * ColumnOverlap * TopRadiusFraction,
            BottomRadius = width / 2f * ColumnOverlap,
            Height = width * 2f * (1f + random.RandfRange(-HeightVariation, HeightVariation)),
            RadialSegments = random.RandiRange(5, 6),
            Rings = 0
        };
    }

    // A twist and a slight lean per column, a touch of brightness either way, and a little rubble at its foot.
    protected override void AddSegmentVisualDetails(WallSegment segment, float width, RandomNumberGenerator random)
    {
        MeshInstance3D column = segment.BodyMesh;
        float lean = Mathf.DegToRad(random.RandfRange(MinLeanDegrees, MaxLeanDegrees));
        float leanToward = random.RandfRange(0f, Mathf.Tau);

        column.Rotation = new Vector3(lean * Mathf.Cos(leanToward), random.RandfRange(0f, Mathf.Tau), lean * Mathf.Sin(leanToward));
        column.SetInstanceShaderParameter("brightness", 1f + random.RandfRange(-BrightnessVariation, BrightnessVariation));
        column.SetInstanceShaderParameter("column_height", column.Mesh.GetAabb().Size.Y);

        int chunks = random.RandiRange(2, 3);

        for (int i = 0; i < chunks; i++)
        {
            float size = width * random.RandfRange(0.12f, 0.22f);
            float angle = random.RandfRange(0f, Mathf.Tau);

            MeshInstance3D chunk = new()
            {
                Mesh = new BoxMesh { Size = new Vector3(size, size * 0.6f, size * random.RandfRange(0.8f, 1.3f)) },
                MaterialOverride = _material,
                Position = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * width * ColumnOverlap * 0.55f + Vector3.Up * size * 0.2f,
                Rotation = new Vector3(random.RandfRange(-0.4f, 0.4f), random.RandfRange(0f, Mathf.Tau), random.RandfRange(-0.4f, 0.4f))
            };
            chunk.SetInstanceShaderParameter("brightness", 0.8f);
            chunk.SetInstanceShaderParameter("column_height", size);
            segment.AddChild(chunk);
        }
    }

    protected override void OnInitialized(Vector3 start, Vector3 end, WallCastData data)
    {
        // A fresh wall lifts the shroud and clears what's left of an earlier one.
        Caster.SetShroudedWhileWallDown(false);

        foreach (Node sibling in GetParent().GetChildren())
        {
            if (sibling != this && sibling is EarthWall { IsDestroyed: true })
            {
                sibling.QueueFree();
            }
        }

        if (data.NavCost > 0f)
        {
            AddNavZone(start, end, data.SegmentWidth, data.NavCost);
        }
    }

    // A box over the whole wall, a segment's width deep, on every machine - each re-cuts its own map.
    private void AddNavZone(Vector3 start, Vector3 end, float width, float cost)
    {
        _navigation = LevelContext.Current.Navigation;

        if (_navigation == null)
        {
            return;
        }

        Vector3 along = end - start;
        along.Y = 0f;
        Vector3 forward = along.LengthSquared() > 0.0001f ? along.Normalized() : Vector3.Forward;

        _navZone = new NavCostZone { Size = new Vector3(width, 4f, along.Length() + width), TravelCost = cost };
        _navigation.AddZone(_navZone);
        _navZone.GlobalTransform = new Transform3D(Basis.LookingAt(forward, Vector3.Up), (start + end) / 2f);
    }

    // Broken through, it stays as a faint shell until the next Build - plain to see where the wall
    // stood - but no longer blocks, costs or counts as a wall. Its Ritual raises a fresh one then.
    public override void Break()
    {
        RemoveNavZone();

        foreach (WallSegment segment in Segments)
        {
            if (IsInstanceValid(segment))
            {
                segment.Fade(ShellTransparency);
                segment.BodyMesh.SetInstanceShaderParameter("shell", 1f);
                segment.CreateTween().TweenProperty(segment.BodyMesh, "position",
                    segment.BodyMesh.Position + Vector3.Down * ShellSink, ShellSinkTime);
            }
        }

        if (IsInstanceValid(Caster))
        {
            Caster.SetShroudedWhileWallDown(true);
        }

        EventBus.Instance.GamePhaseChanged += OnGamePhaseChanged;
    }

    private void OnGamePhaseChanged(GamePhase phase)
    {
        if (phase == GamePhase.Build)
        {
            QueueFree();
        }
    }

    // A shell cleared at Build leaves its Ritual unshrouded.
    public override void _ExitTree()
    {
        EventBus.Instance.GamePhaseChanged -= OnGamePhaseChanged;
        RemoveNavZone();

        if (IsDestroyed && IsInstanceValid(Caster))
        {
            Caster.SetShroudedWhileWallDown(false);
        }
    }

    private void RemoveNavZone()
    {
        if (_navZone != null && IsInstanceValid(_navigation))
        {
            _navigation.RemoveZone(_navZone);
        }

        _navZone = null;
    }
}
