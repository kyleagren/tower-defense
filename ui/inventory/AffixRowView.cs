using Godot;

// Builds the display for a single rolled mod - description (with its rolled value's range
// inline) on the left, its tier as a small badge on the right. Shared by the crafting table's
// bars and the item tooltips, so one mod line renders identically in both
// places rather than two near-duplicate layouts. Description and TierBadge are exposed separately so
// ItemTooltip can wire popups to each - CraftingPanel's bars ignore them.
public readonly struct AffixRow
{
    public readonly Control Root;
    public readonly RichTextLabel Description;
    public readonly Control TierBadge;

    public AffixRow(Control root, RichTextLabel description, Control tierBadge)
    {
        Root = root;
        Description = description;
        TierBadge = tierBadge;
    }
}

public static class AffixRowView
{
    private static readonly Color TierColor = new Color(0.65f, 0.65f, 0.65f);

    // Linked marks the glossary terms in the description and lets the mouse reach them. Without
    // details, the value's range and the tier are hidden but keep their space.
    public static AffixRow Build(RolledAffix roll, bool linked = false, bool showDetails = true)
    {
        HBoxContainer row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };

        // Draws its children on top of each other, at the size of the largest.
        MarginContainer descriptions = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        row.AddChild(descriptions);

        RichTextLabel detailed = BuildDescription(roll.BuildInlineRangeDescription(linked), linked && showDetails);
        descriptions.AddChild(detailed);

        Label tier = new Label { Text = $"T{roll.Tier}", MouseFilter = Control.MouseFilterEnum.Stop };
        tier.AddThemeColorOverride("font_color", TierColor);
        row.AddChild(tier);

        if (!showDetails)
        {
            detailed.Modulate = Colors.Transparent;
            tier.Modulate = Colors.Transparent;
            tier.MouseFilter = Control.MouseFilterEnum.Ignore;
            descriptions.AddChild(BuildDescription(roll.BuildDescription(linked), reachable: false));
        }

        return new AffixRow(row, detailed, tier);
    }

    private static RichTextLabel BuildDescription(string text, bool reachable)
    {
        return new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Off,
            Text = text,
            MouseFilter = reachable ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore
        };
    }
}
