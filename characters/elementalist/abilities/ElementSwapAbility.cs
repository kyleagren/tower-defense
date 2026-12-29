using Godot;

// Steps to the next element, in the ring's order. Shares its slot with ElementPickAbility.
public partial class ElementSwapAbility : Ability
{
    [Export] public override float BaseCooldown { get; protected set; } = 0f;

    public override string DisplayName => "Swap";
    public override string Description => "Switch the staff to the next element. Hold to pick one.";

    private Elementalist Wielder => (Elementalist)Character;

    // The swap has nothing of its own to scale, so its slot's gear goes to the staff's shots.
    public float ShotAreaScale => ScaledArea(1f);
    public float ShotDuration(float baseDuration) => ScaledDuration(baseDuration);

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
