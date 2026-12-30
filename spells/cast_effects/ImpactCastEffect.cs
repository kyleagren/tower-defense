using Godot;

// Marks a spot and lands one blast on it after a delay: whatever stands there when it lands is hit,
// not whatever stood there when it was cast.
public class ImpactCastEffect : CastEffect
{
    public override void Cast(SpellCastContext context, Node3D spawnPoint, Ritual caster)
    {
        ImpactCastData data = context.Impact;

        Vector3? point = caster.LandingPoint(context);

        if (data?.Scene == null || point == null)
        {
            return;
        }

        float radius = data.Radius * (context.Area?.Multiplier.Value ?? 1f);

        DelayedImpact impact = data.Scene.Instantiate<DelayedImpact>();
        LevelContext.Current.LevelRoot.AddChild(impact);

        DamagePacket damage = context.Damage;
        float force = context.RagdollForce.Value;
        SpellHit spellHit = context.SpellHit;
        impact.Initialize(point.Value, spawnPoint.GlobalPosition, radius, data.Delay,
            (enemy, push) => enemy.TakeDamage(spellHit.CreateHit(damage, push * force)));

        LevelContext.Current.SpellEffects.ShowImpact(data.Scene, point.Value, spawnPoint.GlobalPosition, radius, data.Delay);
    }
}
