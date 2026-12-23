using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class TsunamiSpell : Spell
{
    [Export] public PackedScene SweepScene { get; private set; }
    [Export] public float BaseWaveWidth { get; private set; } = 5f;
    [Export] public float BaseSweepSpeed { get; private set; } = 6f;
    [Export] public float BaseSweepDuration { get; private set; } = 2.5f;
    // Kilograms - above a Grunt, below a Brute.
    [Export] public float BaseMaxCarriedMass { get; private set; } = 200f;
    [Export] public float BaseSweptRecovery { get; private set; } = 6f;
    // For enemies too heavy to carry, from 0 to 1.
    [Export] public float BaseHeavySlow { get; private set; } = 0.5f;
    [Export] public float BaseHeavySlowDuration { get; private set; } = 2f;

    // Once per enemy.
    [Export] public override float BaseWaterDamage { get; protected set; } = 40f;
    [Export] public override float BaseCastTime { get; protected set; } = 1.5f;
    [Export] public override float BaseCooldown { get; protected set; } = 15f;
    [Export] public override int BaseManaCost { get; protected set; } = 25;

    public override string Name => "Tsunami";
    public override IReadOnlyList<Tag> Tags => new List<Tag> { Tag.Water, Tag.AoE, Tag.Duration, Tag.Traveling };
    public override string Glyph => "ᛇ";
    public override string Description => "Sends a wide wave rolling along the ground that damages every enemy it reaches and carries them away with it. Heavy enemies can't be carried, and are slowed instead.";

    protected override void AddComponents(SpellCastContext context)
    {
        context.CastEffect = new SweepCastEffect();
        context.Area = new AreaCastData();
        context.Sweep = new SweepCastData
        {
            Scene = SweepScene,
            Radius = BaseWaveWidth / 2f,
            Speed = BaseSweepSpeed,
            Duration = BaseSweepDuration,
            Carry = new CarryCastData
            {
                MaxMass = BaseMaxCarriedMass,
                RecoveryDuration = BaseSweptRecovery,
                HeavySlow = BaseHeavySlow,
                HeavySlowDuration = BaseHeavySlowDuration
            }
        };
    }
}
