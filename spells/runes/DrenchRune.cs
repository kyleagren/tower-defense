using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class DrenchRune : OnHitRune
{
    [Export] public float CritChance { get; private set; } = 0.1f;
    [Export] public float Duration { get; private set; } = 3f;

    private static readonly Tag[] _tags = { Tag.Utility };

    public override string Name => "Drench";

    public override IReadOnlyList<Tag> RequiredTags => new List<Tag> { Tag.Water };

    public override IReadOnlyList<Tag> Tags => _tags;

    public override string Description =>
        $"Water damage also drenches the enemies it hits: Sentinels have +{CritChance * 100f:0.#}% chance to crit them for {Duration:0.#}s.";

    public override string EffectLabel => "Enemies drenched";

    public override bool OnHit(OnHitContext hit)
    {
        if (hit.Damage.WaterDamage > 0f && hit.Target.ApplyDebuff(new DrenchedAilment(CritChance, Duration)))
        {
            CountEffect(hit.Attribution);
        }

        return false;
    }
}
