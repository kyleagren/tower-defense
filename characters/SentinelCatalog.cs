using Godot;
using System.Collections.Generic;

// Each Sentinel's SentinelDefinition, by CharacterId. A lookup rather than an export on each
// Sentinel scene, since the character sheet needs one with no Sentinel in the level to ask.
public static class SentinelCatalog
{
    private static readonly Dictionary<CharacterId, string> _definitionPaths = new()
    {
        [CharacterId.Soldier] = "res://assets/sentinels/soldier_definition.tres",
        [CharacterId.Tank] = "res://assets/sentinels/tank_definition.tres",
        [CharacterId.Elementalist] = "res://assets/sentinels/elementalist_definition.tres"
    };

    // Every Sentinel that can be played, in the order menus list them.
    public static IReadOnlyList<CharacterId> Playable { get; } =
        new[] { CharacterId.Soldier, CharacterId.Tank, CharacterId.Elementalist };

    // Read every frame (regen reads MaxHealth), so each is loaded once and kept.
    private static readonly Dictionary<CharacterId, SentinelDefinition> _loaded = new();

    public static SentinelDefinition Definition(CharacterId character)
    {
        if (!_loaded.TryGetValue(character, out SentinelDefinition definition))
        {
            definition = GD.Load<SentinelDefinition>(_definitionPaths[character]);
            _loaded[character] = definition;
        }

        return definition;
    }

    private static readonly Dictionary<CharacterId, string> _scenePaths = new()
    {
        [CharacterId.Soldier] = "res://characters/soldier/soldier.tscn",
        [CharacterId.Tank] = "res://characters/tank/tank.tscn",
        [CharacterId.Elementalist] = "res://characters/elementalist/elementalist.tscn"
    };

    private static readonly Dictionary<CharacterId, GlossaryEntry[]> _slotAbilities = new();

    // What a Sentinel's ability in a slot is called and does, whether or not one is in the level.
    public static GlossaryEntry SlotAbility(CharacterId character, int slot)
    {
        if (!_slotAbilities.TryGetValue(character, out GlossaryEntry[] abilities))
        {
            abilities = ReadSlotAbilities(character);
            _slotAbilities[character] = abilities;
        }

        return abilities[slot];
    }

    // Only the ability nodes know, so this makes a Sentinel to ask. It never enters the tree, so none
    // of it runs.
    private static GlossaryEntry[] ReadSlotAbilities(CharacterId character)
    {
        Sentinel sentinel = GD.Load<PackedScene>(_scenePaths[character]).Instantiate<Sentinel>();
        GlossaryEntry[] abilities = new GlossaryEntry[sentinel.AbilitySlots.Count];

        for (int slot = 0; slot < abilities.Length; slot++)
        {
            Ability ability = sentinel.AbilitySlots[slot];
            abilities[slot] = new GlossaryEntry(ability.DisplayName, ability.Description);
        }

        sentinel.Free();
        return abilities;
    }
}
