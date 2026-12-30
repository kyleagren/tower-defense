using Godot;

// One element's basic attack for the Elementalist's staff.
[GlobalClass]
public partial class StaffAttack : Resource
{
    [Export] public Tag Element { get; private set; } = Tag.Fire;
    // Of the staff's damage, to each enemy it hits.
    [Export] public float DamageMultiplier { get; private set; } = 1f;
    // Of the staff's attack speed. The wait belongs to the shot fired, so swapping element can't skip it.
    [Export] public float AttackSpeedMultiplier { get; private set; } = 1f;
    [Export] public float Range { get; private set; } = 30f;
    // How many enemies it can hit before it ends, or 0 for no limit. A burst ends it on the first.
    [Export] public int MaxHits { get; private set; } = 1;
    [Export] public float RagdollForce { get; private set; } = 15f;
    // The shot Empower makes of this one. Null on an empowered attack.
    [Export] public StaffAttack Empowered { get; private set; }

    // Null for an attack that lands instantly or drops an impact.
    [Export] public PackedScene ShotScene { get; private set; }
    [Export] public float Speed { get; private set; } = 30f;
    // The size of what the shot sweeps through, across its flight.
    [Export] public float Width { get; private set; } = 0.4f;
    [Export] public float Height { get; private set; } = 0.4f;
    // How much bigger than its scene the shot is drawn.
    [Export] public float ShotScale { get; private set; } = 1f;
    // Above 0, the whole shot grows as it flies until it's this wide at the end of its range.
    [Export] public float EndWidth { get; private set; }

    // 0 for a shot that doesn't burst.
    [Export] public float BurstRadius { get; private set; }
    [Export] public PackedScene BurstScene { get; private set; }
    // Rather than fizzling there.
    [Export] public bool BurstsAtRangeEnd { get; private set; }

    // Opened where the shot bursts, at its BurstRadius, in place of the burst's own hit.
    [Export] public PackedScene WhirlpoolScene { get; private set; }
    [Export] public float WhirlpoolDuration { get; private set; }

    // Dropped from the sky onto the crosshair instead of firing a shot, blasting BurstRadius.
    [Export] public PackedScene ImpactScene { get; private set; }
    // From firing to landing.
    [Export] public float ImpactDelay { get; private set; } = 0.5f;

    // For an instant attack: how it's drawn, and how far it jumps between enemies.
    [Export] public PackedScene ArcScene { get; private set; }
    [Export] public float ChainRange { get; private set; } = 5f;
}
