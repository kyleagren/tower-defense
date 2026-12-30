// The shared, hand-authored definition of a mod - everything that's identical across every roll
// of it. What actually varies per item (Tier, Value) lives on RolledAffix instead.
public class Affix
{
    public string Name;
    public string DescriptionTemplate;
    public AffixType AffixType;
    public StatId Stat;
    public EquipmentSlot[] AllowedSlots = System.Array.Empty<EquipmentSlot>();
    public CharacterId RestrictedCharacter = CharacterId.AnySentinel;
    public AffixTierRange[] TierTable = System.Array.Empty<AffixTierRange>();
    public AffixTag[] Tags = System.Array.Empty<AffixTag>();
    public bool IsFlatValue;
    public AffixGroup Group = AffixGroup.None;

    // The ability slot this mod's text names through its {ability} token, or -1.
    public int AbilitySlot = -1;

    public string ResolvedTemplate => ResolveTemplate(linked: false);

    // The template with its glossary terms filled in. A mod for one Sentinel names that Sentinel's
    // ability; any other names the selected Sentinel's, so the same item reads "Singularity Duration"
    // on a Soldier and names Tank's slot on a Tank. Linked is for BBCode text.
    public string ResolveTemplate(bool linked)
    {
        CharacterId character = RestrictedCharacter == CharacterId.AnySentinel
            ? PlayerProfiles.Local.SelectedCharacter
            : RestrictedCharacter;

        string text = AbilitySlot < 0
            ? DescriptionTemplate
            : DescriptionTemplate.Replace("{ability}", Glossary.AbilityTerm(character, AbilitySlot));

        return Glossary.Format(text, linked);
    }

    public bool ConflictsWith(Affix other) => other.Stat == Stat || (Group != AffixGroup.None && other.Group == Group);

    // The character half of "can this mod roll here", parallel to AllowedSlots' slot half. An
    // unrestricted mod rolls on anything; a restricted one only on an item already bound to that
    // same character, so an unbound (AnySentinel) item can never pick up a character-specific mod.
    public bool IsAvailableTo(CharacterId character)
    {
        return RestrictedCharacter == CharacterId.AnySentinel || RestrictedCharacter == character;
    }
}
