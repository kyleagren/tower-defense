using Godot;

// Sentinels are likelier to crit this enemy.
public class DrenchedAilment : Debuff
{
    private static readonly Tag[] _elements = { Tag.Water };

    private readonly float _critChance;
    private float _remainingDuration;

    public DrenchedAilment(float critChance, float duration)
    {
        _critChance = Mathf.Max(critChance, 0f);
        _remainingDuration = duration;
    }

    public override Tag[] Elements => _elements;

    public override DebuffType Type => DebuffType.Drenched;

    public override float CritChanceBonus => _critChance;

    protected override float Magnitude => _critChance;

    public override bool Tick(Enemy enemy, float delta)
    {
        _remainingDuration -= delta;
        return _remainingDuration > 0f;
    }

    public override Godot.Collections.Array ToNetwork() => new() { (int)Type, _critChance, _remainingDuration };

    public static DrenchedAilment Decode(Godot.Collections.Array data) => new(data[1].AsSingle(), data[2].AsSingle());
}
