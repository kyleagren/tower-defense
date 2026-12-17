using Godot;
using System.Collections.Generic;

// Water consuming Fire, one way: drops a patch of scalding steam under the enemy.
[GlobalClass]
public partial class ScaldingZoneRune : ReactionRune
{
    [Export] public float Radius { get; private set; } = 3f;
    [Export] public float Duration { get; private set; } = 4f;
    [Export] public float SlowPercent { get; private set; } = 0.25f;
    // Of the triggering hit, dealt each second to everything standing in the steam.
    [Export] public float DamagePercentPerSecond { get; private set; } = 0.3f;

    public override string Name => "Scalding Zone";

    public override IReadOnlyList<Tag> RequiredTags => new List<Tag> { Tag.Water };

    public override string Description =>
        $"When Water meets a Fire Status, consumes it to leave scalding steam for {Duration:0.#}s: everything in it is slowed {SlowPercent * 100f:0.#}% and takes {DamagePercentPerSecond * 100f:0.#}% of the hit as Water damage each second. At most {ScaldingZone.MaxPerRitual} per Ritual.";

    public override string EffectLabel => "Scalding Zones";

    public override bool OnHit(OnHitContext hit)
    {
        if (hit.Target.Status != Tag.Fire || hit.Damage.DominantElement != Tag.Water)
        {
            return false;
        }

        ScaldingZone.Spawn(hit.Target.GlobalPosition, Radius, Duration, SlowPercent, hit.Damage.Total * DamagePercentPerSecond, hit.Attribution);
        CountEffect(hit.Attribution);
        return true;
    }
}
