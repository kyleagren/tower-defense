using Godot;

// Earth Wall's own: it stands until broken through, lays a travel cost under its footprint so enemies
// route around it, and only enemies whose path runs through it attack it. Its segments are rough stone
// columns - five or six sided, slightly tapered, overlapping, each a little taller or shorter than its
// neighbours. Broken through, it stands as a translucent shell until the next Build.
public partial class EarthWall : Wall
{
    private const float HeightVariation = 0.08f;
    private const float TopRadiusFraction = 0.85f;

    // Drawn wider than their spacing, so neighbours overlap. Only the look - collision, segment count
    // and health stay as the spacing sets them.
    private const float ColumnOverlap = 1.3f;

    private const float ShellTransparency = 0.75f;

    private static readonly StandardMaterial3D _material = new() { AlbedoColor = DamageTypeColors.Get(null) };

    private CostedNavigationRegion _navigation;
    private NavCostZone _navZone;

    public override bool BreachOnly => true;

    public override bool FootprintContains(Vector3 point) => _navZone != null && _navZone.Contains(point);

    protected override Material SegmentMaterial => _material;

    protected override uint SegmentLayer => PhysicsLayers.EnemyBarrier;

    // Seeded by where the column stands, so every machine raises the very same ones.
    public static Mesh SegmentMesh(float width, Vector3 groundPosition)
    {
        RandomNumberGenerator random = new() { Seed = (uint)GD.Hash(groundPosition.Snapped(Vector3.One * 0.01f)) };

        return new CylinderMesh
        {
            TopRadius = width / 2f * ColumnOverlap * TopRadiusFraction,
            BottomRadius = width / 2f * ColumnOverlap,
            Height = width * 2f * (1f + random.RandfRange(-HeightVariation, HeightVariation)),
            RadialSegments = random.RandiRange(5, 6),
            Rings = 0
        };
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
