using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// What every game term means. Text names a term by its id in square brackets: [armor] shows the term's
// own name, and [armor|Armored] shows "Armored". Entries can name each other, in circles too.
public static class Glossary
{
    private const string AbilityPrefix = "ability:";

    private static readonly Regex _term = new(@"\[(?<id>[^\]|]+)(\|(?<text>[^\]]+))?\]");

    private static readonly Dictionary<string, GlossaryEntry> _entries = new()
    {
        ["armor"] = new("Armor", "Reduces the damage of every hit you take, before your [shield] absorbs any of it. "
            + "Half as effective against projectiles."),
        ["shield"] = new("Shield", "Absorbs whatever damage gets past your [armor], before your health takes any. "
            + "Twice as effective against projectiles. "
            + $"Recharges after {GameRules.ShieldRegenDelay:0.#} seconds without being hit.")
    };

    // An ability's entry is its own name and description.
    public static string AbilityTerm(CharacterId character, int slot) => $"[{AbilityPrefix}{character}:{slot}]";

    public static GlossaryEntry Get(string id)
    {
        if (!id.StartsWith(AbilityPrefix))
        {
            return _entries[id];
        }

        string[] parts = id[AbilityPrefix.Length..].Split(':');
        return SentinelCatalog.SlotAbility(Enum.Parse<CharacterId>(parts[0]), int.Parse(parts[1]));
    }

    // Linked makes each term something the mouse can point at, for BBCode text.
    public static string Format(string text, bool linked) => _term.Replace(text, match =>
    {
        string id = match.Groups["id"].Value;
        string shown = match.Groups["text"].Success ? match.Groups["text"].Value : Get(id).Name;
        return linked ? $"[url={id}]{shown}[/url]" : shown;
    });
}
