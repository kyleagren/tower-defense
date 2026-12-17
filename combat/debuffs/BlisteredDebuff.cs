// Left by BlisterRune. The next hit led by anything but Fire or Water - Physical included, from a
// Ritual or a Sentinel - consumes it, the whole hit multiplied before it lands, and shows the burst
// on every machine. Carries no element, so it isn't an ailment for anything that acts on those.
public class BlisteredDebuff : Debuff
{
    private readonly float _bonusPercent;
    private float _remainingDuration;
    private bool _consumed;

    public BlisteredDebuff(float bonusPercent, float duration)
    {
        _bonusPercent = bonusPercent;
        _remainingDuration = duration;
    }

    public override DebuffType Type => DebuffType.Blistered;

    // The stronger blister stays.
    protected override float Magnitude => _bonusPercent;

    public override DamagePacket ModifyIncomingDamage(Enemy host, Hit hit)
    {
        DamagePacket damage = hit.Damage;

        if (_consumed || hit.Type is HitType.DamageOverTime or HitType.Mirrored || !ConsumesBlister(damage))
        {
            return damage;
        }

        _consumed = true;
        host.ShowBlisterPop();
        return damage * (1f + _bonusPercent);
    }

    public override bool Tick(Enemy enemy, float delta)
    {
        _remainingDuration -= delta;
        return !_consumed && _remainingDuration > 0f;
    }

    // LeadingElement is null when Physical leads.
    private static bool ConsumesBlister(DamagePacket damage) =>
        damage.Total > 0f && damage.LeadingElement is not (Tag.Fire or Tag.Water);
}
