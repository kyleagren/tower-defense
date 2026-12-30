using Godot;
using System;

// One term's explanation. The terms inside it only work once it's pinned.
public partial class GlossaryPopup : PanelContainer
{
    private const float TextWidth = 600f;

    private static readonly Vector2 CursorOffset = new Vector2(12f, 12f);
    private static readonly Color DescriptionColor = new Color(0.8f, 0.8f, 0.8f);
    private static readonly Color BorderColor = new Color(0.45f, 0.45f, 0.45f);

    private readonly Label _name = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
    private readonly PinButton _pin = new();
    private readonly StyleBoxFlat _background = TooltipPanelView.BuildBackgroundStyle(TooltipPanelView.DefaultBackgroundColor);

    private Vector2 _openedAt;

    public event Action PinPressed;

    public string TermId { get; private set; }

    public RichTextLabel Description { get; } = new()
    {
        BbcodeEnabled = true,
        FitContent = true,
        ScrollActive = false,
        CustomMinimumSize = new Vector2(TextWidth, 0f),
        MouseFilter = MouseFilterEnum.Ignore
    };

    public override void _Ready()
    {
        // Blocks whatever is underneath from reacting to the mouse.
        MouseFilter = MouseFilterEnum.Stop;
        Theme = TooltipPanelView.BuildTextTheme(TooltipPanelView.TextSize);

        _background.SetBorderWidthAll(2);
        _background.BorderColor = BorderColor;
        AddThemeStyleboxOverride("panel", _background);

        _pin.Pressed += () => PinPressed?.Invoke();
        Description.AddThemeColorOverride("default_color", DescriptionColor);

        HBoxContainer header = new() { MouseFilter = MouseFilterEnum.Ignore };
        header.AddChild(_name);
        header.AddChild(_pin);

        VBoxContainer content = new() { MouseFilter = MouseFilterEnum.Ignore };
        content.AddChild(header);
        content.AddChild(Description);
        AddChild(content);
    }

    public override void _Process(double delta)
    {
        Fit();
    }

    public void ShowTerm(string id)
    {
        GlossaryEntry entry = Glossary.Get(id);
        TermId = id;
        _name.Text = entry.Name;
        Description.Text = Glossary.Format(entry.Description, linked: true);
        _openedAt = GetViewport().GetMousePosition() + CursorOffset;
        Fit();
    }

    public void Pin()
    {
        // Lets the mouse reach the terms.
        Description.MouseFilter = MouseFilterEnum.Stop;
        _pin.IsPinned = true;
        _background.BorderColor = TooltipPanelView.PinnedBorderColor;
    }

    // Wrapped text only knows its height once it's been laid out, so this runs again after opening.
    private void Fit()
    {
        ResetSize();
        Vector2 room = GetViewportRect().Size - Size;
        Position = _openedAt.Clamp(Vector2.Zero, room.Max(Vector2.Zero));
    }
}
