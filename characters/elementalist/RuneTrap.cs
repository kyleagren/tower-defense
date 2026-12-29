using Godot;
using System.Collections.Generic;
using System.Linq;

// A rune trap's circle on the ground. Drawn on, then turning slowly until it's sprung, when it lights
// up from the middle out and spins up. RuneTrapAbility decides when.
public partial class RuneTrap : Node3D
{
    // A 1m box, scaled to cover the circle. Its shader draws onto the ground inside it.
    [Export] public MeshInstance3D Circle { get; private set; }
    // How far above and below the circle's middle the ground can lie and still be drawn on.
    [Export] public float GroundReach { get; private set; } = 0.4f;
    // An open cylinder 1m tall and 1m in radius, scaled to stand on the circle's edge.
    [Export] public MeshInstance3D Rim { get; private set; }
    [Export] public float RimHeight { get; private set; } = 0.5f;
    [Export] public float SprungRimHeight { get; private set; } = 1.5f;
    [Export] public float DrawTime { get; private set; } = 0.5f;
    [Export] public float SpinDegreesPerSecond { get; private set; } = 10f;
    [Export] public float SprungSpinDegreesPerSecond { get; private set; } = 360f;

    public Tag Element { get; private set; }
    public float Radius { get; private set; }

    // Every trap on the ground, oldest first.
    private static readonly List<RuneTrap> _onGround = new();

    private float _drawn;
    private float _charge;
    private float _chargeTime;
    private float _spin;

    public void Draw(Tag element, Vector3 position, float yaw, float radius)
    {
        Element = element;
        Radius = radius;
        GlobalPosition = position;
        GlobalRotation = new Vector3(0f, yaw, 0f);

        Circle.Scale = new Vector3(radius * 2f, GroundReach * 2f, radius * 2f);
        Circle.SetInstanceShaderParameter("element", ElementTags.All.ToList().IndexOf(element));
        Circle.SetInstanceShaderParameter("rune_color", DamageTypeColors.Get(element));
        Rim.SetInstanceShaderParameter("rune_color", DamageTypeColors.Get(element));
        UpdateCircle();

        // Its own copy, since each trap has a different priority.
        Circle.MaterialOverride = (Material)Circle.MaterialOverride.Duplicate();
        _onGround.Add(this);
        Restack();
    }

    public override void _ExitTree()
    {
        _onGround.Remove(this);
        Restack();
    }

    public void Spring(float fuse)
    {
        _chargeTime = fuse;
    }

    public override void _Process(double delta)
    {
        _drawn = Mathf.Min(1f, _drawn + (float)delta / DrawTime);

        if (_chargeTime > 0f)
        {
            _charge = Mathf.Min(1f, _charge + (float)delta / _chargeTime);
        }

        float speed = Mathf.Lerp(SpinDegreesPerSecond, SprungSpinDegreesPerSecond, _charge);
        _spin = Mathf.Wrap(_spin + Mathf.DegToRad(speed) * (float)delta, 0f, Mathf.Tau);
        UpdateCircle();
    }

    // The newest on top, and all of them under other see-through effects, as part of the ground.
    private static void Restack()
    {
        for (int i = 0; i < _onGround.Count; i++)
        {
            _onGround[i].Circle.MaterialOverride.RenderPriority = i - _onGround.Count;
        }
    }

    private void UpdateCircle()
    {
        Circle.SetInstanceShaderParameter("drawn", _drawn);
        Circle.SetInstanceShaderParameter("charge", _charge);
        Circle.SetInstanceShaderParameter("spin", _spin);

        float rimHeight = Mathf.Lerp(RimHeight, SprungRimHeight, _charge);
        Rim.Scale = new Vector3(Radius, rimHeight, Radius);
        Rim.Position = Vector3.Up * rimHeight / 2f;
        Rim.SetInstanceShaderParameter("drawn", _drawn);
        Rim.SetInstanceShaderParameter("charge", _charge);
    }
}
