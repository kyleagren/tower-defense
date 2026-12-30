using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// One tooltip panel's Controls and content-building logic - header, and mods grouped by type, with
// their tiers and ranges shown in the advanced view. Shared by ItemTooltip (inventory hover, including
// its comparison panels) and ItemNameplateController (the world-space version shown when directly
// looking at a dropped item), so both render from the exact same styling instead of two
// implementations that could drift apart.
public class TooltipPanelView
{
    public const int TextSize = 32;
    // Wide enough for "Prefix" and "Suffix", so both groups' mods line up.
    private const float GroupLabelWidthPerTextSize = 3.2f;
    private static readonly Color EquippedLabelColor = new Color(0.6f, 0.9f, 0.6f);
    private static readonly Color ItemStatsColor = new Color(0.4f, 0.65f, 0.95f);
    public static readonly Color DefaultBackgroundColor = new Color(0.08f, 0.08f, 0.08f);
    public static readonly Color PinnedBorderColor = new Color(0.85f, 0.75f, 0.45f);

    private readonly PanelContainer _panel;
    private readonly Label _equippedLabel;
    private readonly Label _headerLabel;
    private readonly Label _itemStatsLabel;
    private readonly VBoxContainer _body;
    // Null where there's no mouse to point with, which leaves glossary terms unmarked.
    private readonly Action<AffixRow, RolledAffix> _wireRow;
    private readonly int _textSize;
    private readonly PinButton _pin = new() { Visible = false };
    // Matches the pin's width on the other side, so the name stays centered.
    private readonly Control _pinSpacer = new() { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };

    public event Action PinPressed;

    public Item Item { get; private set; }
    public bool IsEquipped { get; private set; }

    public TooltipPanelView(CanvasLayer parent, int textSize, Action<AffixRow, RolledAffix> wireRow = null)
    {
        _textSize = textSize;
        _wireRow = wireRow;

        _panel = new PanelContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Theme = BuildTextTheme(textSize)
        };
        _panel.AddThemeStyleboxOverride("panel", BuildBackgroundStyle(DefaultBackgroundColor));

        VBoxContainer content = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        content.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(content);

        _equippedLabel = new Label { Text = "Equipped", Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _equippedLabel.AddThemeColorOverride("font_color", EquippedLabelColor);
        content.AddChild(_equippedLabel);

        _headerLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        _pinSpacer.CustomMinimumSize = new Vector2(_pin.GetCombinedMinimumSize().X, 0f);
        _pin.Pressed += () => PinPressed?.Invoke();

        HBoxContainer header = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        header.AddChild(_pinSpacer);
        header.AddChild(_headerLabel);
        header.AddChild(_pin);
        content.AddChild(header);

        _itemStatsLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _itemStatsLabel.AddThemeColorOverride("font_color", ItemStatsColor);
        content.AddChild(_itemStatsLabel);

        _body = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        content.AddChild(_body);

        parent.AddChild(_panel);
    }

    public bool Visible => _panel.Visible;
    public Vector2 Size => _panel.Size;
    public Vector2 Position => _panel.Position;
    public Control Root => _panel;

    public void SetPosition(Vector2 position)
    {
        _panel.Position = position;
    }

    public void Show(Item item, bool advanced, bool isEquipped = false, Color? backgroundColor = null)
    {
        Item = item;
        IsEquipped = isEquipped;

        // Everything only the Alt view shows is hidden without giving up its space, so the tooltip
        // never changes size.
        _pin.Visible = _wireRow != null;
        _pinSpacer.Visible = _pin.Visible;
        _pin.SelfModulate = advanced ? Colors.White : Colors.Transparent;
        _pin.MouseFilter = advanced ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;

        _panel.AddThemeStyleboxOverride("panel", BuildBackgroundStyle(backgroundColor ?? DefaultBackgroundColor));

        _equippedLabel.Visible = isEquipped;
        _headerLabel.Text = item.HeaderText;

        if (item is Armor armor)
        {
            _itemStatsLabel.Text = BuildArmorStatsText(armor);
            _itemStatsLabel.Visible = true;
        }
        else if (item is Weapon weapon)
        {
            _itemStatsLabel.Text = BuildWeaponStatsText(weapon);
            _itemStatsLabel.Visible = true;
        }
        else
        {
            _itemStatsLabel.Visible = false;
        }

        BuildBody(item, advanced);

        _panel.Visible = true;

        // Force a fresh fit to whatever's actually shown now - see ItemTooltip's own notes on
        // why a Control's Size needs an explicit reset to shrink back down reliably.
        _panel.Size = Vector2.Zero;
    }

    public void Hide()
    {
        _panel.Visible = false;
    }

    public void Pin()
    {
        StyleBoxFlat background = BuildBackgroundStyle(DefaultBackgroundColor);
        background.SetBorderWidthAll(2);
        background.BorderColor = PinnedBorderColor;
        _panel.AddThemeStyleboxOverride("panel", background);

        // Blocks whatever is underneath from reacting to the mouse.
        _panel.MouseFilter = Control.MouseFilterEnum.Stop;
        _pin.IsPinned = true;
    }

    private static string BuildArmorStatsText(Armor armor)
    {
        List<string> parts = new();
        float armorValue = armor.ResolvedValue(StatId.SentinelArmor);
        float shieldValue = armor.ResolvedValue(StatId.SentinelShield);

        if (armorValue > 0f)
        {
            parts.Add($"Armor: {Mathf.RoundToInt(armorValue)}");
        }

        if (shieldValue > 0f)
        {
            parts.Add($"Shield: {Mathf.RoundToInt(shieldValue)}");
        }

        return string.Join("\n", parts);
    }

    private static string BuildWeaponStatsText(Weapon weapon)
    {
        return string.Join("\n", new[]
        {
            $"Base Attack Damage: {Mathf.RoundToInt(weapon.ResolvedBaseAttackDamage)}",
            $"Base Attack Speed: {weapon.ResolvedBaseAttackSpeed:0.##}",
            $"Base Crit Chance: {Mathf.RoundToInt(weapon.ResolvedBaseCritChance * 100f)}%"
        });
    }

    private void BuildBody(Item item, bool advanced)
    {
        // Free() immediately, not QueueFree() - a deferred free would let old and new rows briefly
        // coexist.
        foreach (Node child in _body.GetChildren())
        {
            child.Free();
        }

        List<RolledAffix> prefixes = item.Affixes.Where(roll => roll.Affix.AffixType == AffixType.Prefix).ToList();
        List<RolledAffix> suffixes = item.Affixes.Where(roll => roll.Affix.AffixType == AffixType.Suffix).ToList();

        if (prefixes.Count > 0)
        {
            _body.AddChild(BuildGroup("Prefix", prefixes, advanced));
        }

        if (suffixes.Count > 0)
        {
            _body.AddChild(BuildGroup("Suffix", suffixes, advanced));
        }
    }

    private HBoxContainer BuildGroup(string label, List<RolledAffix> rolls, bool advanced)
    {
        HBoxContainer group = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };

        Label groupLabel = new Label
        {
            Text = label,
            Modulate = advanced ? Colors.White : Colors.Transparent,
            CustomMinimumSize = new Vector2(_textSize * GroupLabelWidthPerTextSize, 0f),
            VerticalAlignment = VerticalAlignment.Top,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        group.AddChild(groupLabel);

        VBoxContainer rows = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        foreach (RolledAffix roll in rolls)
        {
            AffixRow built = AffixRowView.Build(roll, linked: _wireRow != null, showDetails: advanced);
            rows.AddChild(built.Root);

            if (advanced)
            {
                _wireRow?.Invoke(built, roll);
            }
        }

        group.AddChild(rows);

        return group;
    }

    public static Theme BuildTextTheme(int size)
    {
        Theme theme = new Theme { DefaultFontSize = size };
        // Percent. Godot's default of 50 is hard to see on a dark background.
        theme.SetConstant("underline_alpha", "RichTextLabel", 100);
        return theme;
    }

    public static StyleBoxFlat BuildBackgroundStyle(Color bgColor)
    {
        return new StyleBoxFlat
        {
            BgColor = bgColor,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 8,
            ContentMarginBottom = 8,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4
        };
    }
}
