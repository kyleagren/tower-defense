// Applied by Tempest to anything inside it too heavy to lift.
public class WindsweptDebuff : SlowDebuff
{
    public WindsweptDebuff(float slowPercent, float duration) : base(slowPercent, duration)
    {
    }

    public override DebuffType Type => DebuffType.Windswept;
}
