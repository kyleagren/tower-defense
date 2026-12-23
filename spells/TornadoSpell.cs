using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class TornadoSpell : Spell
{
    [Export] public PackedScene SweepScene { get; private set; }
    [Export] public float BaseSweepRadius { get; private set; } = 1.5f;
    [Export] public float BaseSweepSpeed { get; private set; } = 5f;
    [Export] public float BaseSweepDuration { get; private set; } = 3.5f;
    [Export] public float BaseTickInterval { get; private set; } = 0.5f;
    [Export] public int BaseMaxCarried { get; private set; } = 5;
    // Kilograms - above a Grunt, below a Brute.
    [Export] public float BaseMaxCarriedMass { get; private set; } = 200f;
    [Export] public float BaseLiftRecovery { get; private set; } = 6f;
    // A multiple of the sweep's radius. The dust in tornado_sweep.tscn starts at the same distance.
    [Export] public float BasePullRadius { get; private set; } = 2f;
    [Export] public float BasePullSpeed { get; private set; } = 7f;
    // A share of the sweep's radius.
    [Export] public float BaseLiftRadius { get; private set; } = 0.4f;
    // Of its Wind, moved into the first Status it picks up - 60/40 Wind to that element.
    [Export] public float BaseInfusionShare { get; private set; } = 0.4f;

    // Per tick.
    [Export] public override float BaseWindDamage { get; protected set; } = 8f;
    [Export] public override float BaseCastTime { get; protected set; } = 1.5f;
    [Export] public override float BaseCooldown { get; protected set; } = 12f;
    [Export] public override int BaseManaCost { get; protected set; } = 20;

    public override string Name => "Tornado";
    public override IReadOnlyList<Tag> Tags => new List<Tag> { Tag.Wind, Tag.AoE, Tag.Duration, Tag.Traveling };
    public override string Glyph => "ᛗ";
    public override string Description => $"Sends a tornado along the ground that damages everything inside it and takes on the first element it finds on an enemy. Nearby enemies are drawn to its center, and up to {BaseMaxCarried} that reach it are lifted and carried to the end of its path. Heavy enemies can't be lifted.";

    protected override void AddComponents(SpellCastContext context)
    {
        context.CastEffect = new SweepCastEffect();
        context.Area = new AreaCastData();
        context.Sweep = new SweepCastData
        {
            Scene = SweepScene,
            Radius = BaseSweepRadius,
            Speed = BaseSweepSpeed,
            Duration = BaseSweepDuration,
            TickInterval = BaseTickInterval,
            Carry = new CarryCastData
            {
                MaxEnemies = BaseMaxCarried,
                MaxMass = BaseMaxCarriedMass,
                RecoveryDuration = BaseLiftRecovery,
                PullRadius = BasePullRadius,
                PullSpeed = BasePullSpeed,
                LiftRadius = BaseLiftRadius
            }
        };
        context.Infusion = new InfusionCastData { Share = BaseInfusionShare };
    }
}
