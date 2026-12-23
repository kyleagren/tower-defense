using Godot;

// One strip of a Tsunami's wave. Its edges meet its neighbors' so the wave reads as one surface.
public partial class TsunamiStrip : Node3D
{
    // A flat, unit-wide plane that the shader bends into the wave.
    [Export] public MeshInstance3D Water { get; private set; }
    [Export] public GpuParticles3D Spray { get; private set; }
    [Export] public GpuParticles3D Splash { get; private set; }
    [Export] public float CrashTime { get; private set; } = 1.8f;

    private static readonly StringName _span = "span";
    private static readonly StringName _rise = "rise";
    private static readonly StringName _ground = "ground";
    private static readonly StringName _open = "open";
    private static readonly StringName _crash = "crash";

    // left is its distance from the wave's left end.
    public void Form(float left, float width)
    {
        Water.Scale = new Vector3(width, 1f, 1f);
        Water.SetInstanceShaderParameter(_span, new Vector2(left, left + width));
        Water.SetInstanceShaderParameter(_rise, 0f);
    }

    // An open edge has no neighbor, and slopes down to the ground.
    public void SetShape(float rise, float leftGround, float rightGround, bool leftOpen, bool rightOpen)
    {
        Water.SetInstanceShaderParameter(_rise, rise);
        Water.SetInstanceShaderParameter(_ground, new Vector2(leftGround, rightGround));
        Water.SetInstanceShaderParameter(_open, new Vector2(leftOpen ? 1f : 0f, rightOpen ? 1f : 0f));
    }

    // Outlives the wave: it falls flat where it is and fades as a wet sheen.
    public void Crash()
    {
        Reparent(LevelContext.Current.LevelRoot);
        Spray.Emitting = false;
        Splash.Restart();

        Tween tween = CreateTween();
        tween.TweenMethod(Callable.From<float>(amount => Water.SetInstanceShaderParameter(_crash, amount)), 0f, 1f, CrashTime);
        tween.TweenCallback(Callable.From(QueueFree));
    }
}
