using Godot;

// The staff's look while its next shot is empowered: a pulsing halo on the crystal, a ring turning
// around the shaft, and sparks drawn in. Pausable in the scene rather than inheriting, as another
// player's body doesn't process and this still has to move.
public partial class EmpoweredVisual : Node3D
{
    [Export] public MeshInstance3D Halo { get; private set; }
    [Export] public MeshInstance3D Ring { get; private set; }
    [Export] public GpuParticles3D Sparks { get; private set; }
    // How far past its size the halo starts, before settling.
    [Export] public float FlashScale { get; private set; } = 3f;
    [Export] public float FlashDuration { get; private set; } = 0.25f;

    private StandardMaterial3D _sparkMaterial;
    private Tween _flash;

    public override void _Ready()
    {
        // This staff's own - the scene's material is shared by every instance.
        _sparkMaterial = (StandardMaterial3D)Sparks.MaterialOverride.Duplicate();
        Sparks.MaterialOverride = _sparkMaterial;
    }

    public void SetColor(Color color)
    {
        Halo.SetInstanceShaderParameter("glow_color", color);
        Ring.SetInstanceShaderParameter("glow_color", color);
        _sparkMaterial.AlbedoColor = color;
    }

    public void SetShown(bool shown)
    {
        if (shown == Visible)
        {
            return;
        }

        Visible = shown;
        Sparks.Emitting = shown;
        _flash?.Kill();

        if (shown)
        {
            Sparks.Restart();
            Halo.Scale = Vector3.One * FlashScale;
            _flash = CreateTween();
            _flash.TweenProperty(Halo, "scale", Vector3.One, FlashDuration)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        }
    }
}
