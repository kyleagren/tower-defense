using Godot;
using System.Collections.Generic;

// Splits a navigation mesh's convex polygons along planes. Each new point is made once per edge and
// reused by both polygons sharing that edge, so polygons that touched before still touch after - a
// point on one side only would leave them unconnected.
public class PolygonCutter
{
    // Which side a point is on is exact, so every split is clean. Closeness is handled at the cut: a
    // point that would land within the snap distance of an edge's end reuses that end, so no edge is
    // ever too short for the navigation map to tell apart from its neighbour.
    private const float SideEpsilon = 0.0001f;

    private readonly List<Vector3> _vertices;
    private readonly Dictionary<(int, int, int), int> _cutPoints = new();
    private readonly float _snap;

    public PolygonCutter(Vector3[] vertices, float snap)
    {
        _vertices = new List<Vector3>(vertices);
        _snap = snap;
    }

    public Vector3[] Vertices => _vertices.ToArray();

    public List<int[]> Cut(List<int[]> polygons, IReadOnlyList<Plane> planes)
    {
        for (int planeIndex = 0; planeIndex < planes.Count; planeIndex++)
        {
            List<int[]> next = new(polygons.Count);

            foreach (int[] polygon in polygons)
            {
                Split(polygon, planes[planeIndex], planeIndex, next);
            }

            polygons = next;
        }

        return polygons;
    }

    // A convex polygon split by a plane stays convex on both sides. A vertex on the plane goes to both.
    private void Split(int[] polygon, Plane plane, int planeIndex, List<int[]> output)
    {
        float[] side = new float[polygon.Length];
        bool anyFront = false;
        bool anyBack = false;

        for (int i = 0; i < polygon.Length; i++)
        {
            side[i] = plane.DistanceTo(_vertices[polygon[i]]);
            anyFront |= side[i] > SideEpsilon;
            anyBack |= side[i] < -SideEpsilon;
        }

        if (!anyFront || !anyBack)
        {
            output.Add(polygon);
            return;
        }

        List<int> front = new();
        List<int> back = new();

        for (int i = 0; i < polygon.Length; i++)
        {
            int next = (i + 1) % polygon.Length;

            if (side[i] >= -SideEpsilon)
            {
                AddUnlessRepeat(front, polygon[i]);
            }

            if (side[i] <= SideEpsilon)
            {
                AddUnlessRepeat(back, polygon[i]);
            }

            bool crosses = side[i] > SideEpsilon && side[next] < -SideEpsilon || side[i] < -SideEpsilon && side[next] > SideEpsilon;

            if (crosses)
            {
                int cut = CutPoint(polygon[i], polygon[next], side[i], side[next], planeIndex);
                AddUnlessRepeat(front, cut);
                AddUnlessRepeat(back, cut);
            }
        }

        AddIfPolygon(front, output);
        AddIfPolygon(back, output);
    }

    // A snapped cut can be the very vertex just added.
    private static void AddUnlessRepeat(List<int> polygon, int vertex)
    {
        if (polygon.Count == 0 || polygon[^1] != vertex)
        {
            polygon.Add(vertex);
        }
    }

    // Closes the loop first: a snapped cut can also repeat the first vertex at the end.
    private static void AddIfPolygon(List<int> polygon, List<int[]> output)
    {
        if (polygon.Count > 1 && polygon[^1] == polygon[0])
        {
            polygon.RemoveAt(polygon.Count - 1);
        }

        if (polygon.Count >= 3)
        {
            output.Add(polygon.ToArray());
        }
    }

    // Worked out from the edge's lower vertex index, so both polygons sharing the edge get the very
    // same point. Within the snap distance of either end, it is that end.
    private int CutPoint(int a, int b, float sideA, float sideB, int planeIndex)
    {
        (int low, int high, float sideLow, float sideHigh) = a < b ? (a, b, sideA, sideB) : (b, a, sideB, sideA);

        if (_cutPoints.TryGetValue((low, high, planeIndex), out int index))
        {
            return index;
        }

        float t = sideLow / (sideLow - sideHigh);
        float length = _vertices[low].DistanceTo(_vertices[high]);

        index = t * length < _snap ? low
            : (1f - t) * length < _snap ? high
            : AddVertex(_vertices[low].Lerp(_vertices[high], t));

        _cutPoints[(low, high, planeIndex)] = index;
        return index;
    }

    private int AddVertex(Vector3 position)
    {
        _vertices.Add(position);
        return _vertices.Count - 1;
    }
}
