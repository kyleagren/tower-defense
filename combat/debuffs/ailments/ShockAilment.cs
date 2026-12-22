using Godot;

// The enemy takes more damage from everything, damage-over-time ticks included. True damage is left
// alone: a mirrored hit was already boosted on its way in, and an execute deals exactly what's left.
public class ShockAilment : Debuff
{
    private static readonly Tag[] _elements = { Tag.Lightning };

    private readonly float _bonusPercent;
    private float _remainingDuration;

    public ShockAilment(float bonusPercent, float duration)
    {
        _bonusPercent = Mathf.Max(bonusPercent, 0f);
        _remainingDuration = duration;
    }

    public override Tag[] Elements => _elements;

    public override DebuffType Type => DebuffType.Shock;

    protected override float Magnitude => _bonusPercent;

    public override DamagePacket ModifyIncomingDamage(Enemy host, Hit hit) =>
        hit.Damage.IsTrueDamage ? hit.Damage : hit.Damage * (1f + _bonusPercent);

    public override bool Tick(Enemy enemy, float delta)
    {
        _remainingDuration -= delta;
        return _remainingDuration > 0f;
    }

    public override Godot.Collections.Array ToNetwork() => new() { (int)Type, _bonusPercent, _remainingDuration };

    public static ShockAilment Decode(Godot.Collections.Array data) => new(data[1].AsSingle(), data[2].AsSingle());
}
