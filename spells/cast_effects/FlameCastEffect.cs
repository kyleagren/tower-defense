using Godot;

public class FlameCastEffect : CastEffect
{
    public override bool IsOngoing => true;

    // Fires even with nothing to aim at, along the spawn point's last aim: an ongoing cast that left
    // nothing behind would never start its cooldown.
    public override void Cast(SpellCastContext context, Node3D spawnPoint, Ritual caster)
    {
        Vector3 direction = -spawnPoint.GlobalBasis.Z;

        Flame flame = context.Flame.Scene.Instantiate<Flame>();
        spawnPoint.AddChild(flame);
        flame.Initialize(context, direction, caster);
        LevelContext.Current.SpellEffects.ShowFlame(caster, direction);
    }
}
