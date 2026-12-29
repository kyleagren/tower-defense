using Godot;

// One element's basic attack for the Elementalist's staff.
[GlobalClass]
public partial class StaffAttack : Resource
{
    [Export] public Tag Element { get; private set; } = Tag.Fire;
    // Of the staff's damage, to each enemy it hits.
    [Export] public float DamageMultiplier { get; private set; } = 1f;
    [Export] public float Range { get; private set; } = 30f;
    // How many enemies it can hit before it ends. A burst ends it on the first.
    [Export] public int MaxHits { get; private set; } = 1;
    [Export] public float RagdollForce { get; private set; } = 15f;

    // Null for an attack that lands instantly.
    [Export] public PackedScene ShotScene { get; private set; }
    [Export] public float Speed { get; private set; } = 30f;
    // The size of what the shot sweeps through, across its flight.
    [Export] public float Width { get; private set; } = 0.4f;
    [Export] public float Height { get; private set; } = 0.4f;

    // 0 for a shot that doesn't burst.
    [Export] public float BurstRadius { get; private set; }
    [Export] public PackedScene BurstScene { get; private set; }

    // For an instant attack: how it's drawn, and how far it jumps between enemies.
    [Export] public PackedScene ArcScene { get; private set; }
    [Export] public float ChainRange { get; private set; } = 5f;
}
