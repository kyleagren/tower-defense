using Godot;

// Where a downed Sentinel fell, on every machine: a ring on the ground, a disc that fills it while an
// ally revives them, and their name - through walls, so allies can find them.
public partial class DownedMarker : Node3D
{
    private const float Radius = 1f;
    private const float RingThickness = 0.06f;
    private const float NameHeight = 1.5f;
    // Just above the ground, so the ring doesn't flicker against it.
    private const float Lift = 0.03f;

    private static readonly Material _ringMaterial = GD.Load<Material>("res://characters/visual_effects/downed_ring.tres");
    private static readonly Material _fillMaterial = GD.Load<Material>("res://characters/visual_effects/downed_fill.tres");

    private MeshInstance3D _fill;
    private Label3D _name;
    private Tween _fillTween;

    public override void _Ready()
    {
        Visible = false;
        // A downed ally's body is a copy with processing off on every other machine; the fill must still run.
        ProcessMode = ProcessModeEnum.Always;

        AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = Radius - RingThickness, OuterRadius = Radius },
            MaterialOverride = _ringMaterial,
            Position = Vector3.Up * Lift,
            Scale = new Vector3(1f, 0.2f, 1f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        _fill = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = Radius, BottomRadius = Radius, Height = 0.01f, RadialSegments = 32 },
            MaterialOverride = _fillMaterial,
            Position = Vector3.Up * Lift,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        AddChild(_fill);

        _name = new Label3D
        {
            Position = Vector3.Up * NameHeight,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true
        };

        AddChild(_name);
    }

    // The downed player's own screen leaves the name off - they know who they are.
    public void ShowFor(string playerName, bool showName)
    {
        _name.Text = playerName;
        _name.Visible = showName;
        StopReviveFill();
        Visible = true;
    }

    // Timed on each machine from when it hears the revive started.
    public void StartReviveFill(float duration)
    {
        StopReviveFill();
        _fill.Visible = true;
        _fillTween = CreateTween();
        _fillTween.TweenMethod(Callable.From<float>(SetFill), 0f, 1f, duration);
    }

    public void StopReviveFill()
    {
        _fillTween?.Kill();
        _fillTween = null;
        _fill.Visible = false;
    }

    // Never a zero scale, which Godot warns about.
    private void SetFill(float fraction)
    {
        float scale = Mathf.Max(fraction, 0.001f);
        _fill.Scale = new Vector3(scale, 1f, scale);
    }
}
