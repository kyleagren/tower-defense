using Godot;

// A ring of frost racing out over the ground to a radius, with whatever particles its scene holds.
public partial class FrostPulse : Node3D, IImpactVisual
{
    // A 1m box, scaled to cover the pulse. Its shader draws onto the surfaces inside it.
    [Export] public MeshInstance3D Volume { get; private set; }
    [Export] public GpuParticles3D[] Bursts { get; private set; } = [];
    [Export] public float Height { get; private set; } = 3f;
    [Export] public float Duration { get; private set; } = 0.7f;
    // Long enough for the last particle to finish.
    [Export] public float Lifetime { get; private set; } = 1.2f;

    public void Show(Vector3 position, float radius)
    {
        GlobalPosition = position;
        Volume.Scale = new Vector3(radius * 2f, Height, radius * 2f);
        Volume.SetInstanceShaderParameter("radius", radius);
        SetProgress(0f);

        foreach (GpuParticles3D burst in Bursts)
        {
            burst.Restart();
        }

        Tween tween = CreateTween();
        tween.TweenMethod(Callable.From<float>(SetProgress), 0f, 1f, Duration);
        tween.TweenInterval(Mathf.Max(0f, Lifetime - Duration));
        tween.TweenCallback(Callable.From(QueueFree));
    }

    private void SetProgress(float progress)
    {
        Volume.SetInstanceShaderParameter("progress", progress);
    }
}
