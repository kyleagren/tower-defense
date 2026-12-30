using Godot;

// design_reference.md's Converge (Characters): a field that drags enemies in and roots them. Shares its slot and
// cooldown with Repel.
public partial class ConvergeAbility : PlacedFieldAbility
{
    // Newtons per meter from the center - a spring, so the pull eases off as enemies arrive, and
    // heavier enemies come in slower.
    [Export] public float PullStiffness { get; private set; } = 720f;

    public override string DisplayName => "Singularity";
    public override string Description => "A field at the crosshair drags enemies in and pins them there. Hold to throw them out in pulses instead.";

    protected override void ConfigureField(EffectVolume field)
    {
        ((ConvergeField)field).Configure(PullStiffness);
    }
}
