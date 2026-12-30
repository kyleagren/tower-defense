using Godot;

// The button in a tooltip's corner: a faint pin, then an X once it's pinned.
public partial class PinButton : Button
{
    private const string PinIconPath = "res://glossary/pin.svg";
    private const string CloseIconPath = "res://glossary/close.svg";

    private static readonly Color UnpinnedColor = new Color(1f, 1f, 1f, 0.45f);

    public bool IsPinned
    {
        set
        {
            Icon = GD.Load<Texture2D>(value ? CloseIconPath : PinIconPath);
            Modulate = value ? Colors.White : UnpinnedColor;
        }
    }

    public PinButton()
    {
        Flat = true;
        FocusMode = FocusModeEnum.None;
        SizeFlagsVertical = SizeFlags.ShrinkBegin;
        IsPinned = false;
    }
}
