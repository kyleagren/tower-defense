// Carried off by a wave: can't move or attack until it lets go. Separate from being lifted, so one can
// follow the other.
public class SweptAilment : HardCCAilment
{
    private static readonly Tag[] _elements = { Tag.Water };

    public SweptAilment(float activeDuration, float recoveryDuration) : base(activeDuration, recoveryDuration)
    {
    }

    public override Tag[] Elements => _elements;

    public override DebuffType Type => DebuffType.Swept;
}
