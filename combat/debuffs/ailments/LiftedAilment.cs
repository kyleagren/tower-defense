// Held aloft by the wind: can't move or attack until whatever holds it lets go. The holder ends it, or
// the duration does if that never comes.
public class LiftedAilment : HardCCAilment
{
    private static readonly Tag[] _elements = { Tag.Wind };

    public LiftedAilment(float activeDuration, float recoveryDuration) : base(activeDuration, recoveryDuration)
    {
    }

    public override Tag[] Elements => _elements;

    public override DebuffType Type => DebuffType.Lifted;
}
