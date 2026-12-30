using Godot;

// A spinning jet of water that shoots up out of the ground, hangs, then drops back, throwing spray.
public partial class Geyser : Node3D, IImpactVisual
{
    [Export] public MeshInstance3D Column { get; private set; }
    [Export] public GpuParticles3D Spray { get; private set; }
    [Export] public float ColumnHeight { get; private set; } = 4f;
    // The column's radius as a share of the burst's.
    [Export] public float ColumnWidth { get; private set; } = 0.35f;
    [Export] public float RiseTime { get; private set; } = 0.15f;
    [Export] public float HangTime { get; private set; } = 0.35f;
    [Export] public float FallTime { get; private set; } = 0.35f;

    public void Show(Vector3 position, float radius)
    {
        GlobalPosition = position;
        float width = radius * ColumnWidth;
        SetColumnHeight(width, 0f);
        Column.SetInstanceShaderParameter("fade", 0f);
        Spray.Restart();

        Tween tween = CreateTween();
        tween.TweenMethod(Callable.From<float>(height => SetColumnHeight(width, height)), 0f, ColumnHeight, RiseTime)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenInterval(HangTime);
        tween.TweenMethod(Callable.From<float>(height => SetColumnHeight(width, height)), ColumnHeight, 0f, FallTime)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.Parallel().TweenMethod(Callable.From<float>(fade => Column.SetInstanceShaderParameter("fade", fade)), 0f, 1f, FallTime);
        tween.TweenInterval(Mathf.Max(0f, (float)Spray.Lifetime - RiseTime - HangTime - FallTime));
        tween.TweenCallback(Callable.From(QueueFree));
    }

    // The column is a unit cylinder, so it's raised by half its height to keep its base on the ground.
    private void SetColumnHeight(float width, float height)
    {
        Column.Scale = new Vector3(width, Mathf.Max(height, 0.01f), width);
        Column.Position = Vector3.Up * height / 2f;
    }
}
