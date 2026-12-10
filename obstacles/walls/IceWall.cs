using Godot;

// Ice Wall's own: it melts away after its duration if nobody breaks it, and its segments are
// four-sided ice spikes.
public partial class IceWall : Wall
{
    private static readonly StandardMaterial3D _material = new() { AlbedoColor = DamageTypeColors.Get(Tag.Cold) };

    private float _durationRemaining;
    private bool _hasDuration;

    protected override Material SegmentMaterial => _material;

    public static Mesh SegmentMesh(float width, Vector3 groundPosition) => new CylinderMesh
    {
        TopRadius = 0f,
        BottomRadius = width / 2f,
        Height = width * 2f,
        RadialSegments = 4
    };

    protected override void OnInitialized(Vector3 start, Vector3 end, WallCastData data)
    {
        _hasDuration = data.WallDuration.Value > 0f;
        _durationRemaining = data.WallDuration.Value;
    }

    public override void _Process(double delta)
    {
        if (!_hasDuration)
        {
            return;
        }

        _durationRemaining -= (float)delta;
        if (_durationRemaining <= 0f)
        {
            _hasDuration = false;
            Expire();
        }
    }
}
