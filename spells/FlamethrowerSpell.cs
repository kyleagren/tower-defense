using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class FlamethrowerSpell : Spell
{
    [Export] public PackedScene FlameScene { get; private set; }
    [Export] public float BaseHalfWidth { get; private set; } = 0.75f;
    [Export] public float BaseDuration { get; private set; } = 4f;
    [Export] public float BaseTickInterval { get; private set; } = 0.25f;
    [Export] public float BaseTurnDegreesPerSecond { get; private set; } = 45f;

    // Per tick.
    [Export] public override float BaseFireDamage { get; protected set; } = 10f;
    [Export] public override float BaseRange { get; protected set; } = 6f;
    [Export] public override float BaseCastTime { get; protected set; } = 1f;
    [Export] public override float BaseCooldown { get; protected set; } = 4f;
    [Export] public override int BaseManaCost { get; protected set; } = 20;

    public override string Name => "Flamethrower";
    public override IReadOnlyList<Tag> Tags => new List<Tag> { Tag.Fire, Tag.AoE, Tag.Line, Tag.Duration };
    public override string Glyph => "ᚠ";
    public override string Description => "Pours out a stream of fire that turns slowly to follow its target, burning every enemy in it for as long as they stay inside.";

    protected override void AddComponents(SpellCastContext context)
    {
        context.CastEffect = new FlameCastEffect();
        context.Area = new AreaCastData();
        context.Flame = new FlameCastData
        {
            Scene = FlameScene,
            HalfWidth = BaseHalfWidth,
            Duration = BaseDuration,
            TickInterval = BaseTickInterval,
            TurnDegreesPerSecond = BaseTurnDegreesPerSecond
        };
    }
}
