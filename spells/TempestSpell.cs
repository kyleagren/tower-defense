using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class TempestSpell : Spell
{
    [Export] public PackedScene StormScene { get; private set; }
    [Export] public float BaseStormRadius { get; private set; } = 4f;
    [Export] public float BaseStormDuration { get; private set; } = 10f;
    // Kilograms - above a Grunt, below a Brute.
    [Export] public float BaseMaxCarriedMass { get; private set; } = 200f;
    [Export] public float BaseLiftRecovery { get; private set; } = 6f;
    [Export] public float BaseHeavySlow { get; private set; } = 0.5f;
    // Of its Wind, moved into the first Status it picks up - 60/40 Wind to that element.
    [Export] public float BaseInfusionShare { get; private set; } = 0.4f;

    // Per second of storm.
    [Export] public override float BaseWindDamage { get; protected set; } = 5f;
    [Export] public override float BaseRange { get; protected set; } = 12f;
    [Export] public override float BaseCastTime { get; protected set; } = 1.5f;
    [Export] public override float BaseCooldown { get; protected set; } = 35f;
    [Export] public override int BaseManaCost { get; protected set; } = 35;

    public override string Name => "Tempest";
    public override IReadOnlyList<Tag> Tags => new List<Tag> { Tag.Wind, Tag.AoE, Tag.Duration };
    public override string Glyph => "ᛜ";
    public override string Description => "Summons a great storm in one spot that sweeps up everyone inside it and holds them aloft until it passes, taking on the first element it finds. Enemies too heavy to lift are slowed.";

    protected override void AddComponents(SpellCastContext context)
    {
        context.CastEffect = new BombardmentCastEffect();
        context.Area = new AreaCastData();
        context.Bombardment = new BombardmentCastData
        {
            Scene = StormScene,
            Radius = BaseStormRadius,
            Duration = BaseStormDuration,
            Carry = new CarryCastData
            {
                MaxMass = BaseMaxCarriedMass,
                RecoveryDuration = BaseLiftRecovery,
                HeavySlow = BaseHeavySlow
            }
        };
        context.Infusion = new InfusionCastData { Share = BaseInfusionShare };
    }
}
