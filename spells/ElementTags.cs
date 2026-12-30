using System.Collections.Generic;

// Which Tag values are elements. Tag also holds spell shapes and rune categories, so anything that
// treats a Tag as an element asks here instead of keeping its own list.
public static class ElementTags
{
    private static readonly Tag[] _all = { Tag.Fire, Tag.Water, Tag.Cold, Tag.Lightning, Tag.Wind };

    public static IReadOnlyList<Tag> All => _all;

    // Its place in All, which is how shaders tell elements apart.
    public static int IndexOf(Tag element) => System.Array.IndexOf(_all, element);

    // A spell's element: the first element among its tags. Null for a spell with none.
    public static Tag? Of(Spell spell)
    {
        foreach (Tag tag in spell.Tags)
        {
            if (System.Array.IndexOf(_all, tag) >= 0)
            {
                return tag;
            }
        }

        return null;
    }
}
