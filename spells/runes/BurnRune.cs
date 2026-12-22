using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class BurnRune : OnHitRune
{
    // Of the hit's Fire damage. Kept well under Ignition's, which needs two elements to set off.
    [Export] public float BurnDamagePercent { get; private set; } = 0.15f;
    [Export] public float Duration { get; private set; } = 3f;

    private static readonly Tag[] _tags = { Tag.Utility };

    public override string Name => "Burn";

    public override IReadOnlyList<Tag> RequiredTags => new List<Tag> { Tag.Fire };

    public override IReadOnlyList<Tag> Tags => _tags;

    public override string Description =>
        $"Fire damage also burns the enemies it hits for {BurnDamagePercent * 100f:0.#}% of that damage over {Duration:0.#}s.";

    public override string EffectLabel => "Enemies burned";

    public override bool OnHit(OnHitContext hit)
    {
        float burnDamage = hit.Damage.FireDamage * BurnDamagePercent;

        if (burnDamage > 0f && hit.Target.ApplyDebuff(new BurnAilment(burnDamage, Duration, hit.Attribution)))
        {
            CountEffect(hit.Attribution);
        }

        return false;
    }
}
