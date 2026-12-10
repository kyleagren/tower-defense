using Godot;

// Raises the wall once for each wave: the moment its Ritual stands, in Build after a breach, or mid-wave
// if the wall never rose for this one (a Ritual left broken through Build and repaired late) - but
// never twice for the same wave, so a breached wall stays down until the next Build.
[GlobalClass]
public partial class EarthWallCastTrigger : CastTrigger
{
    public override bool ShouldCast(Ritual caster, SpellCastContext context) =>
        context.Wall != null && caster.WaveOfLastCast != LevelContext.Current.WaveServed;
}
