using Godot;

// Detonate's look on the staff: a prismatic shell over the crystal that grows and brightens through
// the channel, lighting the ground around it. Pausable in the scene rather than inheriting, as another
// player's body doesn't process and this still has to move.
public partial class PrismaticCharge : Node3D
{
    [Export] public MeshInstance3D Shell { get; private set; }
    [Export] public MeshInstance3D Halo { get; private set; }
    [Export] public OmniLight3D Light { get; private set; }
    // Relative to the crystal's size at rest. It starts just past the empowered crystal.
    [Export] public float StartScale { get; private set; } = 1.6f;
    [Export] public float FullScale { get; private set; } = 2.2f;
    [Export] public float FullLightEnergy { get; private set; } = 4f;
    // How far past full the flash goes, and how long it takes to fade.
    [Export] public float FlashStrength { get; private set; } = 2f;
    [Export] public float FlashDuration { get; private set; } = 0.3f;

    private Tween _tween;

    public void Begin(float duration)
    {
        _tween?.Kill();
        Visible = true;
        SetCharge(0f);

        _tween = CreateTween();
        _tween.TweenMethod(Callable.From<float>(SetCharge), 0f, 1f, duration);
    }

    public void End(bool detonated)
    {
        _tween?.Kill();

        if (!detonated)
        {
            Visible = false;
            return;
        }

        _tween = CreateTween();
        _tween.TweenMethod(Callable.From<float>(SetCharge), FlashStrength, 0f, FlashDuration);
        _tween.TweenCallback(Callable.From(Hide));
    }

    private void SetCharge(float charge)
    {
        Shell.Scale = Vector3.One * Mathf.Lerp(StartScale, FullScale, charge);
        Halo.Scale = Vector3.One * (1f + charge);
        Shell.SetInstanceShaderParameter("charge", charge);
        Halo.SetInstanceShaderParameter("charge", charge);
        Light.LightEnergy = FullLightEnergy * charge;
    }
}
