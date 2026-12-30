using Godot;
using System.Collections.Generic;

// The popups explaining terms: any number pinned, and at most one that isn't.
public partial class GlossaryPopups : Control
{
    private readonly List<GlossaryPopup> _pinned = new();
    private GlossaryPopup _unpinned;

    // The text whose term the mouse is on.
    private RichTextLabel _hoveredText;

    // Whether the unpinned popup's term is in something pinned. Otherwise Alt is holding open the
    // tooltip the term is in, rather than the popup.
    private bool _isTermInPinned;

    public IEnumerable<GlossaryPopup> Open
    {
        get
        {
            foreach (GlossaryPopup popup in _pinned)
            {
                yield return popup;
            }

            if (_unpinned != null)
            {
                yield return _unpinned;
            }
        }
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta)
    {
        if (_unpinned != null && !IsHeldOpen() && !IsMouseOnTermOrPopup())
        {
            CloseUnpinned();
        }
    }

    // Lets the terms in some text open popups.
    public void Wire(RichTextLabel text, bool isPinned)
    {
        text.MetaHoverStarted += id =>
        {
            _hoveredText = text;
            _isTermInPinned = isPinned;
            ShowTerm(id.AsString());
        };

        text.MetaHoverEnded += _ =>
        {
            if (_hoveredText == text)
            {
                _hoveredText = null;
            }
        };
    }

    public void CloseAll()
    {
        CloseUnpinned();
        _pinned.ForEach(popup => popup.QueueFree());
        _pinned.Clear();
    }

    private bool IsHeldOpen() => _isTermInPinned && Input.IsActionPressed("advanced_tooltip");

    private bool IsMouseOnTermOrPopup()
    {
        // The text can be freed under the mouse, when a tooltip is rebuilt or its popup is closed.
        bool isOnTerm = IsInstanceValid(_hoveredText) && _hoveredText.IsVisibleInTree();
        return isOnTerm || _unpinned.GetGlobalRect().HasPoint(GetGlobalMousePosition());
    }

    private void ShowTerm(string id)
    {
        CloseUnpinned();

        GlossaryPopup popup = new();
        _unpinned = popup;
        AddChild(popup);
        popup.ShowTerm(id);
        popup.PinPressed += () => TogglePin(popup);
    }

    private void TogglePin(GlossaryPopup popup)
    {
        if (_pinned.Remove(popup))
        {
            popup.QueueFree();
            return;
        }

        if (_pinned.Find(pinned => pinned.TermId == popup.TermId) is GlossaryPopup earlier)
        {
            _pinned.Remove(earlier);
            earlier.QueueFree();
        }

        _unpinned = null;
        _pinned.Add(popup);
        popup.Pin();
        Wire(popup.Description, isPinned: true);
    }

    private void CloseUnpinned()
    {
        _unpinned?.QueueFree();
        _unpinned = null;
    }
}
