using Godot;

// What tells the staff's elements apart beyond color: each has its own particles around the crystal.
// Pausable in the scene rather than inheriting, as another player's body doesn't process and this
// still has to move.
public partial class ElementAura : Node3D
{
    [Export] public GpuParticles3D Fire { get; private set; }
    [Export] public GpuParticles3D Water { get; private set; }
    [Export] public GpuParticles3D Cold { get; private set; }
    [Export] public GpuParticles3D Lightning { get; private set; }
    // Circles the crystal, leaving its particles behind as a streak.
    [Export] public GpuParticles3D Wind { get; private set; }
    [Export] public Node3D WindSpinner { get; private set; }
    [Export] public float WindSpinDegreesPerSecond { get; private set; } = 720f;

    // The last element's particles finish on their own.
    public void SetElement(Tag element)
    {
        Fire.Emitting = element == Tag.Fire;
        Water.Emitting = element == Tag.Water;
        Cold.Emitting = element == Tag.Cold;
        Lightning.Emitting = element == Tag.Lightning;
        Wind.Emitting = element == Tag.Wind;
    }

    public override void _Process(double delta)
    {
        WindSpinner.RotateObjectLocal(Vector3.Up, Mathf.DegToRad(WindSpinDegreesPerSecond) * (float)delta);
    }
}
