using Godot;
using System.Collections.Generic;

// The single canonical element -> color mapping, shared by floating combat text and the Status gem
// over an enemy's health bar. The two agree on every element except Water, which is deeper on the gem
// so it can't be mistaken for Cold.
public static class DamageTypeColors
{
    private static readonly Color Physical = new Color(0.75f, 0.6f, 0.42f);
    private static readonly Color TrueDamage = Colors.Black;
    private static readonly Color DefaultOutline = Colors.Black;
    private static readonly Color TrueDamageOutline = Colors.White;

    private static readonly Dictionary<Tag, Color> _elementColors = new()
    {
        [Tag.Fire] = new Color(1f, 0.5f, 0f),
        [Tag.Water] = new Color(0.3f, 0.55f, 1f),
        [Tag.Cold] = new Color(0.6f, 0.85f, 1f),
        [Tag.Lightning] = new Color(0.72f, 0.55f, 1f),
        [Tag.Wind] = new Color(0.55f, 0.92f, 0.59f)
    };

    private static readonly Dictionary<Tag, Color> _statusOverrides = new()
    {
        [Tag.Water] = new Color(0.1f, 0.3f, 0.95f)
    };

    // Physical falls back to the neutral physical color.
    public static Color Get(Tag? element)
    {
        return element.HasValue && _elementColors.TryGetValue(element.Value, out Color color) ? color : Physical;
    }

    // Fill and outline resolve together because true damage inverts the pair: every other number is
    // color-on-black, so black-on-white is the one combination that can't be mistaken for an
    // element. Picking either half alone would render it invisible against the other.
    public static (Color Fill, Color Outline) GetForDamage(DamagePacket damage)
    {
        return damage.IsTrueDamage
            ? (TrueDamage, TrueDamageOutline)
            : (Get(NumberElement(damage)), DefaultOutline);
    }

    // Wind when it's the largest share of the hit, Physical included - the same test that makes a hit
    // swirl. DominantElement leaves Wind out, since Wind never becomes a Status.
    private static Tag? NumberElement(DamagePacket damage)
    {
        float largestOther = Mathf.Max(Mathf.Max(damage.PhysicalDamage, damage.FireDamage),
            Mathf.Max(Mathf.Max(damage.WaterDamage, damage.ColdDamage), damage.LightningDamage));

        return damage.WindDamage > 0f && damage.WindDamage >= largestOther ? Tag.Wind : damage.DominantElement;
    }

    // A spell's own dominant damage element misses anything that deals no direct damage at all -
    // Ice Wall carries Tag.Cold for identity and build-crafting but has no FireDamage/ColdDamage of
    // its own to be dominant, so Get(spell.BaseDamage.DominantElement) resolves it to the neutral
    // white/grey. Falling back to the spell's own Tags list catches that (and any future
    // damage-less elemental spell) without special-casing Ice Wall.
    public static Color GetForSpell(Spell spell)
    {
        Tag? dominant = spell.BaseDamage.DominantElement;

        if (dominant.HasValue && _elementColors.TryGetValue(dominant.Value, out Color dominantColor))
        {
            return dominantColor;
        }

        foreach (Tag tag in spell.Tags)
        {
            if (_elementColors.TryGetValue(tag, out Color tagColor))
            {
                return tagColor;
            }
        }

        return Physical;
    }

    // The color for an enemy carrying this element as its Status.
    public static Color GetStatusColor(Tag element)
    {
        return _statusOverrides.TryGetValue(element, out Color color) ? color : Get(element);
    }
}
