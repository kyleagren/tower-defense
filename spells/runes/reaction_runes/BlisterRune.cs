using Godot;
using System.Collections.Generic;

// Fire consuming Water, one way: blisters the enemy, so its next hit led by anything but Fire or
// Water deals more damage.
[GlobalClass]
public partial class BlisterRune : ReactionRune
{
    [Export] public float BonusDamagePercent { get; private set; } = 0.3f;
    [Export] public float Duration { get; private set; } = 6f;

    public override string Name => "Blister";

    public override IReadOnlyList<Tag> RequiredTags => new List<Tag> { Tag.Fire };

    public override string Description =>
        $"When Fire meets a Water Status, consumes it to blister the enemy for {Duration:0.#}s. Its next hit led by anything but Fire or Water deals {BonusDamagePercent * 100f:0.#}% more damage.";

    public override string EffectLabel => "Blisters";

    public override bool OnHit(OnHitContext hit)
    {
        if (hit.Target.Status != Tag.Water || hit.Damage.DominantElement != Tag.Fire)
        {
            return false;
        }

        if (hit.Target.ApplyDebuff(new BlisteredDebuff(BonusDamagePercent, Duration)))
        {
            CountEffect(hit.Attribution);
        }

        return true;
    }
}
