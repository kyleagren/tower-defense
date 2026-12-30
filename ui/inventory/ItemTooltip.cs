using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// A hover tooltip for Items, replacing Godot's built-in Control.TooltipText mechanism entirely.
// The built-in tooltip is wrapped in an internal popup-style window that closes itself on
// ui_cancel (Escape) - which read as the tooltip flickering shut and instantly reopening the
// moment the mouse so much as twitches.
//
// Event-driven, not polled: MouseEntered/MouseExited and FocusEntered/FocusExited (real Godot
// signals) track which registered control is hovered or focused, ItemDragController.Changed (already fires on every pickup/place/swap/sell/
// buy/craft) catches a slot's contents changing while the mouse never left it, and Alt/Ctrl press/
// release (real discrete key events) catch the advanced-view and compare-to-equipped toggles.
//
// Position is anchored to the hovered item's own rect (left side, top-aligned), not the mouse -
// recomputed every frame (harmless, since the item's rect isn't moving). Holding Alt or Ctrl keeps
// the panel open once the mouse leaves the item, until it's over another one, so the mouse can
// cross the gap and hover a tier badge for its nested mod-details popup instead of the panel
// fleeing an approaching cursor.
//
// Ctrl (compare_item) adds up to two more panels comparing the hovered item against whatever's
// equipped in the same slot for the active Sentinel (both rings, for a Ring); Ctrl+Alt shows all
// of them in the advanced view together. compare_item is its own Input Map action, not reused
// from quick_move, even though both default to Ctrl on keyboard - a controller would likely want
// "move this item" and "hold to compare" on different buttons, since they're triggered
// completely differently (a click vs. a hold-while-hovering).
public partial class ItemTooltip : CanvasLayer
{
    private const float PanelGap = 12f;
    private const float NestedCursorOffsetX = 18f;
    private const float NestedCursorOffsetY = 18f;
    private const int MaxComparisonPanels = 2;
    private static readonly Color MutedColor = new Color(0.65f, 0.65f, 0.65f);

    public static ItemTooltip Instance { get; private set; }

    private readonly Dictionary<Control, Func<Item>> _sources = new();

    private TooltipPanelView _mainPanel;
    private readonly List<TooltipPanelView> _comparisonPanels = new();
    private readonly List<TooltipPanelView> _pinnedItems = new();

    private PanelContainer _nestedPanel;
    private Label _nestedHeaderLabel;
    private Label _nestedTagsLabel;
    private GlossaryPopups _glossaryPopups;

    // Behind the panels and across the gaps between them, so the mouse can move around in a tooltip
    // that's held open without hovering the slots it covers.
    private Control _mouseShield;

    private Control _hoveredSource;
    // The control whose item is showing. The mouse can have moved off it.
    private Control _shownSource;
    private Item _currentItem;

    private static bool IsHeldOpen => Input.IsActionPressed("advanced_tooltip") || Input.IsActionPressed("compare_item");
    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _Ready()
    {
        // Added first, so everything but the pinned tooltips is in front of it.
        _mouseShield = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        AddChild(_mouseShield);

        _mainPanel = new TooltipPanelView(this, TooltipPanelView.TextSize, WireRow);

        for (int i = 0; i < MaxComparisonPanels; i++)
        {
            _comparisonPanels.Add(new TooltipPanelView(this, TooltipPanelView.TextSize, WireRow));
        }

        _mainPanel.PinPressed += PinShown;
        _comparisonPanels.ForEach(panel => panel.PinPressed += PinShown);

        _nestedPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Theme = TooltipPanelView.BuildTextTheme(TooltipPanelView.TextSize)
        };
        _nestedPanel.AddThemeStyleboxOverride("panel", TooltipPanelView.BuildBackgroundStyle(TooltipPanelView.DefaultBackgroundColor));

        VBoxContainer nestedContent = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _nestedPanel.AddChild(nestedContent);

        _nestedHeaderLabel = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        nestedContent.AddChild(_nestedHeaderLabel);

        HBoxContainer tagsRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        nestedContent.AddChild(tagsRow);

        Label tagsLabel = new Label { Text = "Tags -", MouseFilter = Control.MouseFilterEnum.Ignore };
        tagsLabel.AddThemeColorOverride("font_color", MutedColor);
        tagsRow.AddChild(tagsLabel);

        _nestedTagsLabel = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        tagsRow.AddChild(_nestedTagsLabel);

        AddChild(_nestedPanel);

        _glossaryPopups = new GlossaryPopups();
        AddChild(_glossaryPopups);

        ItemDragController.Instance.Changed += RefreshContent;
    }

    public override void _ExitTree()
    {
        ItemDragController.Instance.Changed -= RefreshContent;
    }

    // Registers a control whose current item (if any) should show as a tooltip while hovered -
    // looked up live via getItem, not captured once at registration time. Prunes dead keys first:
    // this is an autoload and outlives every hub-scene panel, the same staleness
    // ItemDragController's registries already had to guard against.
    public void Register(Control control, Func<Item> getItem)
    {
        PruneDeadSources();
        _sources[control] = getItem;

        control.MouseEntered += () => OnSourceEntered(control);
        control.MouseExited += () => OnSourceExited(control);
        control.FocusEntered += () => OnSourceEntered(control);
        control.FocusExited += () => OnSourceExited(control);
    }

    // The item a registered control is showing right now, or null.
    public Item ItemFor(Control control)
    {
        return control != null && _sources.TryGetValue(control, out Func<Item> getItem) ? getItem() : null;
    }

    private void PruneDeadSources()
    {
        List<Control> deadKeys = new();

        foreach (Control key in _sources.Keys)
        {
            if (!IsInstanceValid(key))
            {
                deadKeys.Add(key);
            }
        }

        foreach (Control key in deadKeys)
        {
            _sources.Remove(key);
        }
    }

    private void OnSourceEntered(Control control)
    {
        _hoveredSource = control;
        RefreshContent();
    }

    // Guarded by "is this still the hovered control" in case an out-of-order Exited (for a
    // control the mouse already left) arrives after a newer Entered - shouldn't normally happen,
    // but costs nothing to guard against clobbering a genuinely-still-hovered control.
    private void OnSourceExited(Control control)
    {
        if (_hoveredSource != control)
        {
            return;
        }

        _hoveredSource = null;
        RefreshContent();
    }

    // A click outside everything pinned, and outside any term's popup, closes them all.
    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            return;
        }

        IEnumerable<Control> open = _glossaryPopups.Open
            .Concat(_pinnedItems.Concat(_comparisonPanels).Append(_mainPanel).Select(view => view.Root));

        if (!open.Any(panel => panel.Visible && panel.GetGlobalRect().HasPoint(click.Position)))
        {
            CloseAllPinned();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_hoveredSource == null && _currentItem == null)
        {
            return;
        }

        bool relevant = @event.IsActionPressed("advanced_tooltip") || @event.IsActionReleased("advanced_tooltip")
            || @event.IsActionPressed("compare_item") || @event.IsActionReleased("compare_item");

        if (relevant)
        {
            RefreshContent();
        }
    }

    public override void _Process(double delta)
    {
        if (!UiPanelStack.AnyOpen)
        {
            CloseAllPinned();
        }

        UpdatePositions();
        _mouseShield.Visible = _mainPanel.Visible && IsHeldOpen;

        if (_nestedPanel.Visible)
        {
            _nestedPanel.Position = GetViewport().GetMousePosition() + new Vector2(NestedCursorOffsetX, NestedCursorOffsetY);
        }
    }

    private void UpdatePositions()
    {
        if (_shownSource == null || !IsInstanceValid(_shownSource))
        {
            return;
        }

        Rect2 sourceRect = _shownSource.GetGlobalRect();

        // The width of everything shown: the main panel plus the widest visible comparison panel
        // stacked further out, so both always go on the same side of the source.
        float extent = _mainPanel.Size.X;
        float maxComparisonWidth = 0f;
        bool anyComparisonVisible = false;
        float comparisonStackHeight = 0f;

        foreach (TooltipPanelView panel in _comparisonPanels)
        {
            if (!panel.Visible)
            {
                continue;
            }

            anyComparisonVisible = true;
            maxComparisonWidth = Mathf.Max(maxComparisonWidth, panel.Size.X);
            comparisonStackHeight += panel.Size.Y + PanelGap;
        }

        if (anyComparisonVisible)
        {
            extent += PanelGap + maxComparisonWidth;
            comparisonStackHeight -= PanelGap;
        }

        float viewportWidth = GetViewport().GetVisibleRect().Size.X;
        float roomOnLeft = sourceRect.Position.X - PanelGap;
        float roomOnRight = viewportWidth - sourceRect.End.X - PanelGap;
        bool onLeft = roomOnLeft >= extent || roomOnLeft >= roomOnRight;

        // With no room on either side, the panels cover the source rather than leave the screen.
        float mainX = onLeft
            ? Mathf.Max(roomOnLeft, extent) - _mainPanel.Size.X
            : Mathf.Min(sourceRect.End.X + PanelGap, viewportWidth - extent);

        // Clamp the whole stack (main panel, or the taller of main/comparison-stack) to the
        // viewport height - a Ring showing two stacked comparison panels is the case that
        // actually overflows.
        float totalHeight = Mathf.Max(_mainPanel.Size.Y, comparisonStackHeight);
        float viewportHeight = GetViewport().GetVisibleRect().Size.Y;
        float maxY = Mathf.Max(0f, viewportHeight - totalHeight);
        float mainY = Mathf.Clamp(sourceRect.Position.Y, 0f, maxY);

        Vector2 mainPosition = new Vector2(mainX, mainY);
        _mainPanel.SetPosition(mainPosition);
        Rect2 covered = new Rect2(mainPosition, _mainPanel.Size);

        float y = mainPosition.Y;

        foreach (TooltipPanelView panel in _comparisonPanels)
        {
            if (!panel.Visible)
            {
                continue;
            }

            float panelX = onLeft
                ? mainPosition.X - PanelGap - panel.Size.X
                : mainPosition.X + _mainPanel.Size.X + PanelGap;

            panel.SetPosition(new Vector2(panelX, y));
            covered = covered.Merge(new Rect2(panel.Position, panel.Size));
            y += panel.Size.Y + PanelGap;
        }

        // Reaches the slot itself, so crossing the gap doesn't hover the one next to it.
        covered = covered.GrowSide(onLeft ? Side.Right : Side.Left, PanelGap);
        _mouseShield.Position = covered.Position;
        _mouseShield.Size = covered.Size;
    }

    private void RefreshContent()
    {
        bool advanced = Input.IsActionPressed("advanced_tooltip");
        bool compare = Input.IsActionPressed("compare_item");
        Item hovered = ResolveSourceItem();

        // Held open, only another item replaces the one showing.
        if (hovered != null || !IsHeldOpen)
        {
            _currentItem = hovered;
            _shownSource = _hoveredSource;
        }

        if (_currentItem == null || IsPinned(_currentItem) || ItemDragController.Instance.Held != null)
        {
            _mainPanel.Hide();
            HideComparisonPanels();
            HideNestedPopup();
            _currentItem = null;
            return;
        }

        _mainPanel.Show(_currentItem, advanced);

        if (!advanced)
        {
            HideNestedPopup();
        }

        if (compare)
        {
            ShowComparisonPanels(_currentItem, advanced);
        }
        else
        {
            HideComparisonPanels();
        }
    }

    // Pins the item with whatever it's being compared to, as copies in the same places. That leaves
    // the usual panels free for the next item.
    private void PinShown()
    {
        foreach (TooltipPanelView view in _comparisonPanels.Append(_mainPanel))
        {
            if (view.Visible && !IsPinned(view.Item))
            {
                AddPinned(view);
            }
        }

        RefreshContent();
    }

    private void AddPinned(TooltipPanelView shown)
    {
        TooltipPanelView pinned = new TooltipPanelView(this, TooltipPanelView.TextSize, WirePinnedRow);
        // Behind the usual panels, so the item being hovered is always readable.
        MoveChild(pinned.Root, 0);
        pinned.Show(shown.Item, advanced: true, shown.IsEquipped);
        pinned.SetPosition(shown.Position);
        pinned.Pin();
        pinned.PinPressed += () => ClosePinned(pinned);
        _pinnedItems.Add(pinned);
    }

    private bool IsPinned(Item item) => _pinnedItems.Exists(pinned => pinned.Item == item);

    private void ClosePinned(TooltipPanelView pinned)
    {
        _pinnedItems.Remove(pinned);
        pinned.Root.QueueFree();
        HideNestedPopup();
    }

    private void CloseAllPinned()
    {
        _glossaryPopups.CloseAll();

        foreach (TooltipPanelView pinned in _pinnedItems.ToArray())
        {
            ClosePinned(pinned);
        }
    }

    private void ShowComparisonPanels(Item item, bool advanced)
    {
        List<Item> comparisons = GetComparisonItems(item);

        for (int i = 0; i < _comparisonPanels.Count; i++)
        {
            if (i < comparisons.Count)
            {
                _comparisonPanels[i].Show(comparisons[i], advanced, isEquipped: true);
            }
            else
            {
                _comparisonPanels[i].Hide();
            }
        }
    }

    private void HideComparisonPanels()
    {
        foreach (TooltipPanelView panel in _comparisonPanels)
        {
            panel.Hide();
        }
    }

    // Whatever's currently equipped in the hovered item's own slot, for the active Sentinel - both
    // rings for a Ring, excluding the hovered item itself (comparing it to itself is pointless,
    // e.g. hovering something you already have equipped).
    private static List<Item> GetComparisonItems(Item item)
    {
        CharacterId activeCharacter = PlayerProfiles.Local.SelectedCharacter;
        EquippedLoadout loadout = PlayerProfiles.Local.GetLoadout(activeCharacter);

        return loadout.GetEquipped(item.Slot).Where(equipped => equipped != item).ToList();
    }

    private void WireRow(AffixRow row, RolledAffix roll) => WireRow(row, roll, isPinned: false);

    private void WirePinnedRow(AffixRow row, RolledAffix roll) => WireRow(row, roll, isPinned: true);

    private void WireRow(AffixRow row, RolledAffix roll, bool isPinned)
    {
        row.TierBadge.MouseEntered += () => ShowNestedPopup(roll);
        row.TierBadge.MouseExited += HideNestedPopup;
        _glossaryPopups.Wire(row.Description, isPinned);
    }

    private void ShowNestedPopup(RolledAffix roll)
    {
        _nestedHeaderLabel.Text = roll.BuildModHeaderText();
        _nestedTagsLabel.Text = string.Join(", ", roll.Affix.Tags);
        _nestedPanel.Visible = true;
    }

    private void HideNestedPopup()
    {
        _nestedPanel.Visible = false;
    }

    // Suppressed while something's actively held. IsInstanceValid guards against _hoveredSource
    // referencing a control freed without ever firing MouseExited - e.g. leaving the hub scene
    // entirely while a slot happened to be hovered.
    private Item ResolveSourceItem()
    {
        if (_hoveredSource == null || !IsInstanceValid(_hoveredSource) || ItemDragController.Instance.Held != null)
        {
            return null;
        }

        return _sources.TryGetValue(_hoveredSource, out Func<Item> getItem) ? getItem() : null;
    }

    // Combined bounding rect of whatever tooltip panel(s) are currently visible - lets other
    // world-space UI (the ground-item panel) avoid overlapping this.
    public Rect2? GetOccupiedScreenRect()
    {
        Rect2? combined = null;

        void Include(bool visible, Vector2 position, Vector2 size)
        {
            if (!visible)
            {
                return;
            }

            Rect2 rect = new Rect2(position, size);
            combined = combined.HasValue ? combined.Value.Merge(rect) : rect;
        }

        Include(_mainPanel.Visible, _mainPanel.Position, _mainPanel.Size);

        foreach (TooltipPanelView panel in _comparisonPanels.Concat(_pinnedItems))
        {
            Include(panel.Visible, panel.Position, panel.Size);
        }

        Include(_nestedPanel.Visible, _nestedPanel.Position, _nestedPanel.Size);

        foreach (GlossaryPopup popup in _glossaryPopups.Open)
        {
            Include(popup.Visible, popup.Position, popup.Size);
        }

        return combined;
    }
}
