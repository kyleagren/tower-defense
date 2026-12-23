// Applied by Tsunami to anything too heavy for it to carry.
public class WashedOverDebuff : SlowDebuff
{
    public WashedOverDebuff(float slowPercent, float duration) : base(slowPercent, duration)
    {
    }

    public override DebuffType Type => DebuffType.WashedOver;
}
