using Godot;

public partial class WallFootprintMarker : StaticBody3D
{
    // A thin outline in the wall spell's colour on the ground tracing the wall's own footprint, plus a
    // row of collision boxes standing in for the segments that won't physically exist until the wall
    // actually casts (WallProximityCastTrigger needs an enemy nearby - see WallCastEffect). These sit
    // on PlacementBlocked rather than Obstacles specifically so enemies don't collide with a wall
    // that hasn't triggered yet, while ritual placement checks still treat the space as reserved.
    public void Initialize(Vector3 start, Vector3 end, float segmentWidth, bool contiguous, Color color)
    {
        Vector3 localStart = ToLocal(start);
        Vector3 localEnd = ToLocal(end);

        BuildVisual(localStart, localEnd, segmentWidth, color);
        BuildCollision(localStart, localEnd, segmentWidth, contiguous);
    }

    private void BuildVisual(Vector3 localStart, Vector3 localEnd, float segmentWidth, Color color)
    {
        const float BorderThickness = 0.08f;
        float halfWidth = segmentWidth / 2f;

        Vector3 diff = localEnd - localStart;
        Vector3 direction = diff.LengthSquared() > 0.0001f ? diff.Normalized() : Vector3.Forward;
        Vector3 perpendicular = new Vector3(-direction.Z, 0f, direction.X);
        Vector3 up = Vector3.Up * 0.02f;

        Vector3[] inner =
        {
            localStart + perpendicular * halfWidth + up,
            localEnd + perpendicular * halfWidth + up,
            localEnd - perpendicular * halfWidth + up,
            localStart - perpendicular * halfWidth + up
        };

        Vector3[] outer =
        {
            inner[0] + perpendicular * BorderThickness - direction * BorderThickness,
            inner[1] + perpendicular * BorderThickness + direction * BorderThickness,
            inner[2] - perpendicular * BorderThickness + direction * BorderThickness,
            inner[3] - perpendicular * BorderThickness - direction * BorderThickness
        };

        SurfaceTool surfaceTool = new SurfaceTool();
        surfaceTool.Begin(Mesh.PrimitiveType.Triangles);
        MeshBuilder.AddBorderRing(surfaceTool, inner, outer);

        MeshInstance3D visual = new MeshInstance3D
        {
            Mesh = surfaceTool.Commit(),
            MaterialOverride = PreviewMaterials.CreateFlatOverlay(new Color(color.Lightened(0.3f), 0.8f))
        };

        AddChild(visual);
    }

    private void BuildCollision(Vector3 localStart, Vector3 localEnd, float segmentWidth, bool contiguous)
    {
        CollisionLayer = PhysicsLayers.PlacementBlocked;
        CollisionMask = 0;

        int segmentCount = Wall.ComputeSegmentCount(localStart.DistanceTo(localEnd), segmentWidth, contiguous);

        for (int i = 0; i < segmentCount; i++)
        {
            Vector3 ground = Wall.SegmentPosition(localStart, localEnd, i, segmentCount);

            CollisionShape3D collisionShape = new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = Wall.SegmentBoxSize(segmentWidth) },
                Position = Wall.SegmentBoxCenter(ground, segmentWidth)
            };

            AddChild(collisionShape);
        }
    }
}
