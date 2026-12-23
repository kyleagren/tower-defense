using Godot;

public class BeamCastEffect : CastEffect
{
    public override void Cast(SpellCastContext context, Node3D spawnPoint, Ritual caster)
    {
        BeamCastData data = context.Beam;

        // A Resonant cast with nothing in range still fires, along the line its spawn point was aimed.
        if (data?.Scene == null || (caster.CurrentTarget == null && caster.CastPoint == null))
        {
            return;
        }

        // Along the spawn point, which the Ritual has just aimed at its target.
        Vector3 origin = spawnPoint.GlobalPosition;
        Vector3 direction = -spawnPoint.GlobalBasis.Z;
        float length = BeamShape.LengthToTerrain(caster, origin, direction, context.Range.Value);
        float halfWidth = data.HalfWidth * (context.Area?.Multiplier.Value ?? 1f);

        Beam beam = data.Scene.Instantiate<Beam>();
        LevelContext.Current.LevelRoot.AddChild(beam);
        beam.Initialize(origin, direction, length, halfWidth, data, context.Damage, context.RagdollForce.Value, context.SpellHit);
        LevelContext.Current.SpellEffects.ShowBeam(data.Scene, origin, direction, length, halfWidth, beam.Duration);
    }
}
