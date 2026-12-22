using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class ShockRune : OnHitRune
{
    [Export] public float BonusDamagePercent { get; private set; } = 0.15f;
    [Export] public float Duration { get; private set; } = 3f;

    private static readonly Tag[] _tags = { Tag.Utility };

    public override string Name => "Shock";

    public override IReadOnlyList<Tag> RequiredTags => new List<Tag> { Tag.Lightning };

    public override IReadOnlyList<Tag> Tags => _tags;

    public override string Description =>
        $"Lightning damage also shocks the enemies it hits: they take {BonusDamagePercent * 100f:0.#}% more damage from everything for {Duration:0.#}s.";

    public override string EffectLabel => "Enemies shocked";

    public override bool OnHit(OnHitContext hit)
    {
        if (hit.Damage.LightningDamage > 0f && hit.Target.ApplyDebuff(new ShockAilment(BonusDamagePercent, Duration)))
        {
            CountEffect(hit.Attribution);
        }

        return false;
    }
}
