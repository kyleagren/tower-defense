using Godot;
using System.Collections.Generic;

// Splits a navigation mesh's convex polygons along planes. Each new point is made once per edge and
// reused by both polygons sharing that edge, so polygons that touched before still touch after - a
// point on one side only would leave them unconnected.
public class PolygonCutter
{
    private readonly List<Vector3> _vertices;
    private readonly Dictionary<(int, int, int), int> _cutPoints = new();

    // Points closer to a plane than this count as on it, so a cut never makes an edge shorter than the
    // navigation map can tell apart from its neighbour.
    private readonly float _onPlane;

    public PolygonCutter(Vector3[] vertices, float onPlane)
    {
        _vertices = new List<Vector3>(vertices);
        _onPlane = onPlane;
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
            anyFront |= side[i] > _onPlane;
            anyBack |= side[i] < -_onPlane;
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

            if (side[i] >= -_onPlane)
            {
                front.Add(polygon[i]);
            }

            if (side[i] <= _onPlane)
            {
                back.Add(polygon[i]);
            }

            bool crosses = side[i] > _onPlane && side[next] < -_onPlane || side[i] < -_onPlane && side[next] > _onPlane;

            if (crosses)
            {
                int cut = CutPoint(polygon[i], polygon[next], side[i], side[next], planeIndex);
                front.Add(cut);
                back.Add(cut);
            }
        }

        if (front.Count >= 3)
        {
            output.Add(front.ToArray());
        }

        if (back.Count >= 3)
        {
            output.Add(back.ToArray());
        }
    }

    // Worked out from the edge's lower vertex index, so both polygons sharing the edge get the very
    // same point rather than two that differ in the last decimal.
    private int CutPoint(int a, int b, float sideA, float sideB, int planeIndex)
    {
        (int low, int high, float sideLow, float sideHigh) = a < b ? (a, b, sideA, sideB) : (b, a, sideB, sideA);

        if (_cutPoints.TryGetValue((low, high, planeIndex), out int index))
        {
            return index;
        }

        index = _vertices.Count;
        _vertices.Add(_vertices[low].Lerp(_vertices[high], sideLow / (sideLow - sideHigh)));
        _cutPoints[(low, high, planeIndex)] = index;
        return index;
    }
}
