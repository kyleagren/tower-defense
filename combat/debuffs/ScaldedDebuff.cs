// Applied by ScaldingZone to anything standing in it. Its own type, so scalding steam and chilled
// ground stack instead of competing for one slot. No element - the steam's damage is the zone's,
// not an ailment's.
public class ScaldedDebuff : SlowDebuff
{
    public ScaldedDebuff(float slowPercent, float duration) : base(slowPercent, duration)
    {
    }

    public override DebuffType Type => DebuffType.Scalded;
}
