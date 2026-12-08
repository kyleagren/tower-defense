using Godot;

// Building, for the Sentinel it sits on. During build time - Build, or anywhere in the hub - the
// build menu button opens the build menu, and a token slot pressed with R1 held opens it straight
// into authoring that token. In Combat the same token input deploys instead (TokenDeployer).
// Keyboard 1/2/3 stay the Sentinel's abilities; on a keyboard, tokens are authored from inside the
// menu. Held with a Ritual in view, the menu button opens the menu editing that Ritual. Copy, with a
// Ritual in view, places a copy of it on a tap and opens the copy in the menu on a hold.
public partial class Builder : Node
{
    // Not exported, for the same inherited-scene reason as RitualPlacer.Character.
    public Sentinel Character { get; private set; }

    [Export] public BuildMenu Menu { get; private set; }
    [Export] public RitualPlacer Placer { get; private set; }
    [Export] public RitualInteractor Interactor { get; private set; }

    // A press made with a Ritual in view, waiting to tell a tap from a hold: the build menu key (tap
    // opens the menu, hold edits the Ritual) or copy (tap places a copy, hold opens it first).
    private string _heldAction;
    private float _heldFor;

    private static readonly string[] _tokenSlotActions = { "token_slot_1", "token_slot_2", "token_slot_3" };

    private bool CanBuild => Character.CanAct && !UiPanelStack.AnyOpen && !Placer.IsPlacing && LevelContext.Current.IsBuildTime;

    public override void _Ready()
    {
        Character = (Sentinel)GetParent();
        Menu.Confirmed += OnMenuConfirmed;
        Menu.EditNeedsAim += OnEditNeedsAim;
        EventBus.Instance.GamePhaseChanged += OnGamePhaseChanged;
    }

    public override void _ExitTree()
    {
        EventBus.Instance.GamePhaseChanged -= OnGamePhaseChanged;
    }

    // The menu belongs to build time, so leaving it closes the menu, whatever screen it's on.
    private void OnGamePhaseChanged(GamePhase phase)
    {
        Menu.CloseIfOpen();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!CanBuild)
        {
            return;
        }

        // Without the ability modifier, since L1 + Triangle is the Sentinel's fourth ability.
        if (InputChords.IsPressedWithoutAbilityModifier(@event, "open_build_menu"))
        {
            GetViewport().SetInputAsHandled();

            if (Interactor.RitualInView == null)
            {
                Menu.Open();
                return;
            }

            BeginHold("open_build_menu");
            return;
        }

        // R1 + d-pad left is Token 1.
        if (@event.IsActionPressed("copy_ritual") && !InputChords.TokenModifierHeld)
        {
            GetViewport().SetInputAsHandled();

            if (Interactor.RitualInView != null)
            {
                BeginHold("copy_ritual");
            }

            return;
        }

        if (@event is not InputEventJoypadButton || !InputChords.TokenModifierHeld)
        {
            return;
        }

        for (int token = 0; token < _tokenSlotActions.Length; token++)
        {
            if (@event.IsActionPressed(_tokenSlotActions[token]))
            {
                Menu.Open(token);
                GetViewport().SetInputAsHandled();
                return;
            }
        }
    }

    private void BeginHold(string action)
    {
        _heldAction = action;
        _heldFor = 0f;
    }

    private void EndHold()
    {
        HoldProgress.Clear(_heldAction);
        _heldAction = null;
    }

    public override void _Process(double delta)
    {
        if (_heldAction == null)
        {
            return;
        }

        if (!CanBuild)
        {
            EndHold();
            return;
        }

        bool released = !Input.IsActionPressed(_heldAction);

        if (!released)
        {
            _heldFor += (float)delta;
            HoldProgress.Set(_heldAction, _heldFor / GameRules.AbilityHoldThreshold);

            if (_heldFor < GameRules.AbilityHoldThreshold)
            {
                return;
            }
        }

        string action = _heldAction;
        EndHold();
        Ritual ritual = Interactor.RitualInView;

        if (action == "open_build_menu")
        {
            if (!released && ritual != null)
            {
                Menu.OpenEditing(ritual);
            }
            else
            {
                Menu.Open();
            }
        }
        else if (ritual != null)
        {
            Copy(ritual, placeAtOnce: released);
        }
    }

    private void Copy(Ritual ritual, bool placeAtOnce)
    {
        if (!Menu.TryLoadCopy(ritual))
        {
            Interactor.ShowNotice($"You haven't learned {ritual.Spell.Name}.");
            return;
        }

        if (placeAtOnce)
        {
            Menu.PlaceCurrentBuild();
        }
        else
        {
            Menu.OpenOnCurrentBuild();
        }
    }

    private void OnMenuConfirmed(Spell spell, Godot.Collections.Array<Rune> runes)
    {
        Placer.BeginPlacement(spell, runes);
    }

    // An edit that gave the Ritual Bearing or Anchor: aim it where it stands, then send the edit.
    private void OnEditNeedsAim(Ritual ritual, Godot.Collections.Array<Rune> runes)
    {
        Placer.BeginAimOnly(ritual, runes, pick =>
        {
            if (IsInstanceValid(ritual))
            {
                LevelContext.Current.RitualRoster.RequestEdit(ritual, runes, pick);
            }
        });
    }
}
