using Godot;

// Steps to the next element, in the ring's order. Shares its slot with ElementPickAbility.
public partial class ElementSwapAbility : Ability
{
    [Export] public override float BaseCooldown { get; protected set; } = 0f;

    public override string DisplayName => "Attune";
    public override string Description => "Attune the staff to the next element. Hold to pick one.";

    private Elementalist Wielder => (Elementalist)Character;

    // The swap has nothing of its own to scale, so its slot's gear goes to the staff's shots.
    public ShotStats StatsFor(StaffAttack attack) => new(false, Character.AttackDamage * attack.DamageMultiplier,
        ScaledArea(1f), ScaledDuration(Wielder.AilmentDuration), 0f);

    protected override void Activate()
    {
        int count = ElementTags.All.Count;

        for (int i = 0; i < count; i++)
        {
            if (ElementTags.All[i] == Wielder.Element)
            {
                Wielder.SetElement(ElementTags.All[(i + 1) % count]);
                return;
            }
        }
    }
}
