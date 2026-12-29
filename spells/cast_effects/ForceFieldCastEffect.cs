using Godot;

public class ForceFieldCastEffect : CastEffect
{
    public override bool IsOngoing => true;

    public override void Cast(SpellCastContext context, Node3D spawnPoint, Ritual caster)
    {
        ForceField.Raise(caster);
        LevelContext.Current.SpellEffects.RaiseField(caster);
    }
}
