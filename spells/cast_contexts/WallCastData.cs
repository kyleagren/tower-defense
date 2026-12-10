using Godot;
using System;

public class WallCastData
{
    public PackedScene SegmentScene;
    public float SegmentWidth;
    public float SegmentHealth;
    public ScaledStat WallDuration = 0f;
    public float ManaCostPerSegment;
    public float CapacityCostPerSegment;

    // Which kind of wall a cast raises - set by the spell, used by the host's cast and every copy.
    public Func<Wall> CreateWall;

    // One segment's mesh for this kind of wall - the real wall's, and the placement preview's.
    // groundPosition is where it stands, for anything that varies along the wall.
    public Func<float, Vector3, Mesh> SegmentMesh;

    // Segments never further apart than their width, so the wall has no gaps - one more segment than
    // the default spacing gives.
    public bool Contiguous;

    // Above zero, a travel cost laid under the wall's footprint, so enemies route around it and only
    // cross - breaking through - when nothing else reaches the objective.
    public float NavCost;

    // Filled from WallPlacementData during resolve - zero until a wall's endpoints are picked.
    public Vector3 Start;
    public Vector3 End;
}
