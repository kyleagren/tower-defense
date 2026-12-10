using Godot;
using System.Collections.Generic;

// Godot's travel cost is per region, so each cost gets a region of its own, cut from this one's bake.
// Every piece shares the bake's exact vertices, which is what lets the navigation server merge them
// into one connected map - regions baked separately would leave an agent_radius gap at each seam.
// Pieces are cut along every zone's edges first, so a zone's cost covers exactly its box.
public partial class CostedNavigationRegion : NavigationRegion3D
{
    // Its NavCostZone children mark the costed areas. Must sit outside this region, since everything
    // under it is bake source. Ground outside every zone costs this region's own TravelCost.
    [Export] public Node3D CostZones { get; private set; }

    private readonly List<NavigationRegion3D> _pieces = new();

    private LevelContext _level;
    private bool _splitQueued;

    public override void _EnterTree()
    {
        _level = LevelContext.Current;
        _level.Navigation = this;
    }

    public override void _Ready()
    {
        Split();
    }

    // A zone that comes and goes in play - an Earth Wall's footprint.
    public void AddZone(NavCostZone zone)
    {
        CostZones.AddChild(zone);
        QueueSplit();
    }

    // Queued rather than pulled out at once: walls are also freed while a whole level unloads, and
    // removing a node from a tree mid-teardown is refused. Split skips a zone queued for freeing.
    public void RemoveZone(NavCostZone zone)
    {
        zone.QueueFree();
        QueueSplit();
    }

    // Changes in one frame share one re-split.
    private void QueueSplit()
    {
        if (!_splitQueued)
        {
            _splitQueued = true;
            CallDeferred(MethodName.SplitAndAnnounce);
        }
    }

    // The navigation server takes the new pieces in on a later physics frame, so paths asked for before
    // then still see the old map - the announcement waits for it.
    private async void SplitAndAnnounce()
    {
        _splitQueued = false;
        Rid map = GetWorld3D().NavigationMap;
        long before = NavigationServer3D.MapGetIterationId(map);

        Split();

        if (await NavigationReady.WaitFor(this, () => NavigationServer3D.MapGetIterationId(map) != before, "CostedNavigationRegion"))
        {
            _level.NotifyNavigationChanged();
        }
    }

    // Rebuilds the pieces from the current bake - call again after re-baking.
    public void Split()
    {
        foreach (NavigationRegion3D piece in _pieces)
        {
            piece.Enabled = false;
            piece.QueueFree();
        }
        _pieces.Clear();

        List<NavCostZone> zones = new();
        if (CostZones != null)
        {
            foreach (Node child in CostZones.GetChildren())
            {
                if (child is NavCostZone zone && !zone.IsQueuedForDeletion())
                {
                    zones.Add(zone);
                }
            }
        }

        NavigationMesh baked = NavigationMesh;
        if (baked == null || zones.Count == 0)
        {
            Enabled = true;
            return;
        }

        List<int[]> allPolygons = new();
        for (int i = 0; i < baked.GetPolygonCount(); i++)
        {
            allPolygons.Add(baked.GetPolygon(i));
        }

        // Cuts snap to an existing corner within a full cell: the map matches edges by snapping their
        // ends to a grid that size, so two points closer than that can land in the same square.
        PolygonCutter cutter = new(baked.Vertices, baked.CellSize);
        allPolygons = cutter.Cut(allPolygons, CuttingPlanes(zones, baked.CellSize));
        Vector3[] vertices = cutter.Vertices;

        Dictionary<float, List<int[]>> polygonsByCost = new();
        foreach (int[] polygon in allPolygons)
        {
            float cost = CostAt(GlobalTransform * Centroid(vertices, polygon), zones);

            if (!polygonsByCost.TryGetValue(cost, out List<int[]> polygons))
            {
                polygons = new List<int[]>();
                polygonsByCost[cost] = polygons;
            }
            polygons.Add(polygon);
        }

        foreach ((float cost, List<int[]> polygons) in polygonsByCost)
        {
            NavigationRegion3D piece = new()
            {
                NavigationMesh = BuildPiece(baked, vertices, polygons),
                TravelCost = cost,
                NavigationLayers = NavigationLayers,
            };
            AddChild(piece);
            _pieces.Add(piece);
        }

        Enabled = false;
    }

    // Each zone's four side faces, as upright planes in this region's space. Zones turn about Y only. A
    // plane all but on top of one already listed is left out - two cuts a hair apart would make
    // slivers the navigation map can't tell apart.
    private List<Plane> CuttingPlanes(List<NavCostZone> zones, float tolerance)
    {
        List<Plane> planes = new();
        Transform3D toLocal = GlobalTransform.AffineInverse();

        foreach (NavCostZone zone in zones)
        {
            Transform3D local = toLocal * zone.GlobalTransform;

            foreach ((Vector3 axis, float half) in new[] { (local.Basis.X, zone.Size.X / 2f), (local.Basis.Z, zone.Size.Z / 2f) })
            {
                Vector3 normal = axis.Normalized();
                float reach = axis.Length() * half;
                float centre = normal.Dot(local.Origin);
                AddUnlessDuplicate(planes, new Plane(normal, centre + reach), tolerance);
                AddUnlessDuplicate(planes, new Plane(normal, centre - reach), tolerance);
            }
        }

        return planes;
    }

    private static void AddUnlessDuplicate(List<Plane> planes, Plane plane, float tolerance)
    {
        foreach (Plane existing in planes)
        {
            float alignment = existing.Normal.Dot(plane.Normal);

            if (alignment > 0.9999f && Mathf.Abs(existing.D - plane.D) < tolerance
                || alignment < -0.9999f && Mathf.Abs(existing.D + plane.D) < tolerance)
            {
                return;
            }
        }

        planes.Add(plane);
    }

    // Where zones overlap, the costliest wins.
    private float CostAt(Vector3 globalPoint, List<NavCostZone> zones)
    {
        float cost = TravelCost;
        bool inZone = false;

        foreach (NavCostZone zone in zones)
        {
            if (zone.Contains(globalPoint) && (!inZone || zone.TravelCost > cost))
            {
                cost = zone.TravelCost;
                inZone = true;
            }
        }

        return cost;
    }

    private static Vector3 Centroid(Vector3[] vertices, int[] polygon)
    {
        Vector3 sum = Vector3.Zero;
        foreach (int index in polygon)
        {
            sum += vertices[index];
        }
        return sum / polygon.Length;
    }

    // Cell size must match the navigation map's, or the server rejects the mesh.
    private static NavigationMesh BuildPiece(NavigationMesh baked, Vector3[] vertices, List<int[]> polygons)
    {
        Dictionary<int, int> remap = new();
        List<Vector3> pieceVertices = new();
        List<int[]> piecePolygons = new();

        foreach (int[] polygon in polygons)
        {
            int[] mapped = new int[polygon.Length];
            for (int i = 0; i < polygon.Length; i++)
            {
                if (!remap.TryGetValue(polygon[i], out int index))
                {
                    index = pieceVertices.Count;
                    remap[polygon[i]] = index;
                    pieceVertices.Add(vertices[polygon[i]]);
                }
                mapped[i] = index;
            }
            piecePolygons.Add(mapped);
        }

        NavigationMesh piece = new()
        {
            CellSize = baked.CellSize,
            CellHeight = baked.CellHeight,
            Vertices = pieceVertices.ToArray(),
        };
        foreach (int[] polygon in piecePolygons)
        {
            piece.AddPolygon(polygon);
        }
        return piece;
    }
}
