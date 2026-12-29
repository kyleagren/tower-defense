using Godot;
using System.Collections.Generic;

[GlobalClass]
public partial class ForceFieldSpell : Spell
{
    [Export] public PackedScene FieldScene { get; private set; }
    [Export] public float BaseRadius { get; private set; } = 5f;
    [Export] public int BaseCharges { get; private set; } = 8;
    // In kg·m/s, divided by the attacker's mass.
    [Export] public float BaseKnockback { get; private set; } = 2000f;

    // Per retaliation.
    [Export] public override float BaseLightningDamage { get; protected set; } = 40f;
    [Export] public override float BaseCastTime { get; protected set; } = 1f;
    [Export] public override float BaseCooldown { get; protected set; } = 15f;
    [Export] public override int BaseManaCost { get; protected set; } = 30;

    public override bool RequiresTarget => false;
    public override bool CentersOnRitual => true;

    public override string Name => "Force Field";
    public override IReadOnlyList<Tag> Tags => new List<Tag> { Tag.Lightning, Tag.AoE };
    public override string Glyph => "ᛒ";
    public override string Description => "Surrounds nearby rituals with a charged field. Enemies that attack one are struck by lightning and thrown back, until the field runs out of charges.";

    protected override void AddComponents(SpellCastContext context)
    {
        context.CastEffect = new ForceFieldCastEffect();
        context.Area = new AreaCastData();
        context.ForceField = new ForceFieldCastData
        {
            Scene = FieldScene,
            Radius = BaseRadius,
            Charges = BaseCharges,
            Knockback = BaseKnockback
        };
    }
}
