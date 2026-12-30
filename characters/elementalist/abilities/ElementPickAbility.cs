using Godot;

// Opens the element ring while the slot is held; releasing it switches to whatever the ring points at.
// Pointing at nothing keeps the current element.
public partial class ElementPickAbility : Ability, IElementPicker
{
    [Export] public override float BaseCooldown { get; protected set; } = 0f;

    public override string DisplayName => "Attune";
    public override string Description => "Pick which element to attune the staff to.";

    public bool IsPickingElement { get; private set; }
    public Tag? CenterElement => Wielder.Element;
    public override bool SuspendsLook => IsPickingElement;

    private Tag? _pointedElement;

    private Elementalist Wielder => (Elementalist)Character;

    public void PointAt(Tag? element)
    {
        _pointedElement = element;
    }

    public override bool TryActivate()
    {
        IsPickingElement = true;
        _pointedElement = null;
        return true;
    }

    protected override void Activate()
    {
        if (_pointedElement is Tag picked)
        {
            Wielder.SetElement(picked);
        }
    }

    public override void OnCharacterDied()
    {
        IsPickingElement = false;
    }

    public override void OnBuildStarted()
    {
        IsPickingElement = false;
    }

    // Polled rather than read from the release event, so a release swallowed while ability input was
    // gated can't leave the ring open.
    public override void _Process(double delta)
    {
        if (!IsPickingElement)
        {
            return;
        }

        if (!Character.CanUseAbilityInput)
        {
            IsPickingElement = false;
        }
        else if (!Input.IsActionPressed(Sentinel.AbilityAction(SlotIndex)))
        {
            IsPickingElement = false;
            Activate();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsPickingElement && InputChords.IsPressedWithoutAbilityModifier(@event, "ui_cancel"))
        {
            IsPickingElement = false;
            GetViewport().SetInputAsHandled();
        }
    }
}
