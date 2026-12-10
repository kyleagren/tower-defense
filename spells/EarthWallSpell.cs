using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class EarthWallSpell : Spell
{
    // Far above any steering zone's cost, so a path crosses a wall only when nothing else reaches the
    // objective.
    private const float WallTravelCost = 1000f;

    [Export] public PackedScene SegmentScene { get; private set; }
    [Export] public float BaseSegmentWidth { get; private set; } = 2f;
    [Export] public float BaseSegmentHealth { get; private set; } = 50f;
    [Export] public float BaseManaCostPerSegment { get; private set; } = 10f;
    [Export] public float BaseCapacityCostPerSegment { get; private set; } = 10f;

    [Export] public override float BaseCastTime { get; protected set; } = 0.5f;
    [Export] public override float BaseCooldown { get; protected set; } = 0f;
    [Export] public override int BaseManaCost { get; protected set; } = 20;
    [Export] public override int BaseCapacityCost { get; protected set; } = 20;

    public override string Name => "Earth Wall";
    public override IReadOnlyList<Tag> Tags => new List<Tag> { Tag.Wall };
    public override string Glyph => "ᛞ";
    public override string Description => "Raises a lasting earthen wall. Enemies route around it, and break through only when it seals every way to the objective.";
    public override bool RequiresTarget => false;

    protected override void AddComponents(SpellCastContext context)
    {
        context.CastEffect = new WallCastEffect();
        context.Wall = new WallCastData
        {
            CreateWall = () => new EarthWall(),
            SegmentMesh = EarthWall.SegmentMesh,
            Contiguous = true,
            SegmentScene = SegmentScene,
            SegmentWidth = BaseSegmentWidth,
            SegmentHealth = BaseSegmentHealth,
            ManaCostPerSegment = BaseManaCostPerSegment,
            CapacityCostPerSegment = BaseCapacityCostPerSegment,
            NavCost = WallTravelCost
        };
        context.CastTrigger = new EarthWallCastTrigger();
    }

    public override PlacementFlow CreatePlacementFlow(RitualPlacer placer, SpellCastContext context) => new WallPlacementFlow(placer, context);
}
