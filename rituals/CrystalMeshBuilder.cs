using Godot;

// Crystal shapes built from a handful of vertices, so Rituals need no modelled assets.
public static class CrystalMeshBuilder
{
    // A ring of points at the origin's height, with one tip above it and one below.
    public static ArrayMesh Bipyramid(int sides, float radius, float upperHeight, float lowerHeight)
    {
        SurfaceTool surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        // No shared smoothing group, so every facet stays sharp.
        surface.SetSmoothGroup(uint.MaxValue);

        Vector3 top = new Vector3(0f, upperHeight, 0f);
        Vector3 bottom = new Vector3(0f, -lowerHeight, 0f);

        for (int i = 0; i < sides; i++)
        {
            Vector3 current = RingPoint(i, sides, radius);
            Vector3 next = RingPoint(i + 1, sides, radius);

            // Godot treats clockwise triangles as front-facing.
            surface.AddVertex(top);
            surface.AddVertex(current);
            surface.AddVertex(next);

            surface.AddVertex(bottom);
            surface.AddVertex(next);
            surface.AddVertex(current);
        }

        surface.GenerateNormals();
        return surface.Commit();
    }

    // A crystal standing on its base at the origin: straight sides up to bodyHeight, then a point
    // tipHeight above that. The base is closed.
    public static ArrayMesh PointedPrism(int sides, float radius, float bodyHeight, float tipHeight)
    {
        SurfaceTool surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetSmoothGroup(uint.MaxValue);

        Vector3 shoulder = Vector3.Up * bodyHeight;
        Vector3 tip = Vector3.Up * (bodyHeight + tipHeight);

        for (int i = 0; i < sides; i++)
        {
            Vector3 current = RingPoint(i, sides, radius);
            Vector3 next = RingPoint(i + 1, sides, radius);

            // Each face clockwise from outside, as Bipyramid's are.
            surface.AddVertex(current + shoulder);
            surface.AddVertex(current);
            surface.AddVertex(next);

            surface.AddVertex(current + shoulder);
            surface.AddVertex(next);
            surface.AddVertex(next + shoulder);

            surface.AddVertex(tip);
            surface.AddVertex(current + shoulder);
            surface.AddVertex(next + shoulder);

            surface.AddVertex(Vector3.Zero);
            surface.AddVertex(next);
            surface.AddVertex(current);
        }

        surface.GenerateNormals();
        return surface.Commit();
    }

    private static Vector3 RingPoint(int index, int sides, float radius)
    {
        float angle = Mathf.Tau * index / sides;
        return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
    }
}
