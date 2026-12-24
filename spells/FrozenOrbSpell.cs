using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class FrozenOrbSpell : Spell
{
    [Export] public PackedScene SweepScene { get; private set; }
    [Export] public float BasePulseRadius { get; private set; } = 2.5f;
    // Until it slows down.
    [Export] public float BaseSweepSpeed { get; private set; } = 6f;
    [Export] public float BaseSweepDuration { get; private set; } = 5f;
    // The shatter's damage, as a multiple of a pulse's.
    [Export] public float BaseShatterMultiplier { get; private set; } = 2f;

    // Per pulse.
    [Export] public override float BaseColdDamage { get; protected set; } = 12f;
    [Export] public override float BaseRange { get; protected set; } = 8f;
    [Export] public override float BaseCastTime { get; protected set; } = 1f;
    [Export] public override float BaseCooldown { get; protected set; } = 8f;
    [Export] public override int BaseManaCost { get; protected set; } = 25;

    public override string Name => "Frozen Orb";
    public override IReadOnlyList<Tag> Tags => new List<Tag> { Tag.Cold, Tag.AoE, Tag.Duration, Tag.Traveling };
    public override string Glyph => "ᛈ";
    public override string Description => "Sends out an orb of ice that slows to a crawl when it reaches enemies, pulsing with cold until it shatters.";

    protected override void AddComponents(SpellCastContext context)
    {
        context.CastEffect = new SweepCastEffect();
        context.Area = new AreaCastData();
        context.Sweep = new SweepCastData
        {
            Scene = SweepScene,
            Radius = BasePulseRadius,
            Speed = BaseSweepSpeed,
            Duration = BaseSweepDuration,
            FinalHitMultiplier = BaseShatterMultiplier
        };
    }
}
