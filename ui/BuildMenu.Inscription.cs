using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// The Ritual Inscription: the spell at the center, the four sockets on the diagonals, and the
// build's actions on the cardinals.
public partial class BuildMenu
{
    // The inscription's actions, on the cardinals clockwise from the top. Sockets fill the diagonals
    // between.
    private const int InscriptionSlots = 8;
    private const int SaveFavoriteSlot = 0;
    private const int ClearAllSlot = 2;
    private const int PlaceSlot = 4;
    private const int SaveTokenSlot = 6;

    // Held to confirm, like repair and destroy, since clearing a near-finished build can't be undone.
    private const float ClearAllHoldSeconds = 1f;

    // A filled socket: tap swaps its rune, holding past the same threshold ability slots use opens
    // the tier wheel.
    private const float TierHoldSeconds = GameRules.AbilityHoldThreshold;

    // Holding Save Favorite names it before saving; a tap saves under the default name.
    private const float NameFavoriteHoldSeconds = GameRules.AbilityHoldThreshold;

    private static readonly Color _placeColor = new Color(0.2f, 0.45f, 0.25f);

    private LineEdit _favoriteNameField;

    // The placed Ritual being edited, or null. Apply rebuilds it in place with the inscription's runes.
    private Ritual _editing;

    private bool IsEditing => _editing != null;

    // An edit that needs an aim step first: Builder runs it, then sends the edit with the pick.
    public event Action<Ritual, Godot.Collections.Array<Rune>> EditNeedsAim;

    // Someone else's Ritual: its limited runes count against its owner, so they're the owner's to change.
    private bool IsEditingOthers => IsEditing && _editing.OwnerId != PlayerProfiles.LocalId;

    private bool IsLockedForEditor(Rune rune) => rune != null && IsEditingOthers && IsLimited(rune);

    public void OpenEditing(Ritual ritual)
    {
        Visible = true;
        UiPanelStack.Push(this, Close, capturesMouse: true, blocksMovement: true);
        EndTokenAuthoring();

        _editing = ritual;
        _closesOnBack = Screen.Inscription;
        _build.Load(ritual.Spell, ritual.RuneSlots);
        ShowInscription(NextEmptySocketSlot(-1));
    }

    private void EndEditing()
    {
        _editing = null;
    }

    // At the owner's gear and with the Ritual's own placement, as the host will price it.
    private SpellCastContext EditedContext(IEnumerable<Rune> runes) => SpellInstance.ResolvePreview(
        _editing.Spell, runes.Where(rune => rune != null), PlayerProfiles.Get(_editing.OwnerId).SelectedSheet, _editing.Placement);

    // An edit pays or refunds only the difference.
    private void ShowEditCost()
    {
        int difference = EditedContext(_build.Sockets).ResolvedManaCost - _editing.ManaCost;
        string text = difference >= 0 ? $"Cost: {difference} / Mana: {_economy.Mana}" : $"Refund: {-difference}";
        SetCostText(Inscription.CostLabel, text, difference > _economy.Mana);
    }

    // Bearing and Anchor need an aim the Ritual never had - a direction, or a spot.
    private bool NeedsNewAim(IEnumerable<Rune> runes)
    {
        SpellCastContext context = EditedContext(runes);

        return (context.FixedAim != null && _editing.Placement is not AimPlacementData)
            || (context.FixedSpot != null && _editing.Placement is not SpotPlacementData);
    }

    // A placed Ritual's build as this player can make it. False, loading nothing, when the spell isn't
    // theirs.
    public bool TryLoadCopy(Ritual ritual)
    {
        if (!KnownSpells.Contains(ritual.Spell))
        {
            return false;
        }

        _build.Load(ritual.Spell, ritual.RuneSlots.Select(CopyableTier).ToArray());
        return true;
    }

    // The same tier if owned, otherwise the highest owned tier of that rune - Common is always owned,
    // and owned tiers run contiguously from it, so that's always a lower one - and nothing if that
    // copy isn't available right now.
    private static Rune CopyableTier(Rune rune)
    {
        if (rune == null)
        {
            return null;
        }

        PlayerProfile profile = PlayerProfiles.Local;
        Rune tier = profile.KnowsRune(rune)
            ? rune
            : profile.HighestOwnedTiers.FirstOrDefault(owned => owned.GetType() == rune.GetType());

        return tier != null && RuneCatalog.IsAvailable(tier) ? tier : null;
    }

    // Starts placing the build as it stands, as Place does, without opening the menu.
    public void PlaceCurrentBuild()
    {
        EmitSignal(SignalName.Confirmed, _build.Spell, new Godot.Collections.Array<Rune>(_build.Runes));
    }

    // The inscription on the build as it stands, for changing it before placing.
    public void OpenOnCurrentBuild()
    {
        EndEditing();
        Visible = true;
        UiPanelStack.Push(this, Close, capturesMouse: true, blocksMovement: true);
        EndTokenAuthoring();
        ShowInscription(PlaceSlot);
    }

    private void ApplyEdit()
    {
        Ritual ritual = _editing;
        Godot.Collections.Array<Rune> runes = new(_build.Runes);
        bool changed = !ritual.RuneSlots.SequenceEqual(_build.Sockets);
        bool needsAim = changed && NeedsNewAim(_build.Sockets);
        Close();

        if (!changed || !IsInstanceValid(ritual))
        {
            return;
        }

        if (needsAim)
        {
            EditNeedsAim?.Invoke(ritual, runes);
        }
        else
        {
            LevelContext.Current.RitualRoster.RequestEdit(ritual, runes);
        }
    }

    // Socket 0 is top-left, then clockwise. Wheel slots count clockwise from the top, so the sockets
    // sit on the odd slots and top-left is the last of them.
    private static int SocketSlot(int socket) => (socket * 2 + InscriptionSlots - 1) % InscriptionSlots;

    private static int SocketAt(int slot) => RitualInscription.IsSocketSlot(slot) ? (slot + 1) / 2 % 4 : -1;

    // The first empty socket after afterSocket, wrapping around, or Place once every socket is full.
    private int NextEmptySocketSlot(int afterSocket)
    {
        int socket = _build.NextEmptySocket(afterSocket);
        return socket >= 0 ? SocketSlot(socket) : PlaceSlot;
    }

    private void ShowInscription(int highlighted)
    {
        SetScreen(Screen.Inscription);
        Inscription.SetItems(BuildInscriptionItems(), BuildHoldSeconds(), highlighted);
        ShowInscriptionInfo(highlighted);
    }

    private List<RadialWheelItem> BuildInscriptionItems()
    {
        RadialWheelItem[] items = new RadialWheelItem[InscriptionSlots];

        items[SaveFavoriteSlot] = new RadialWheelItem { Label = "Save Favorite", Color = _actionColor };
        items[ClearAllSlot] = new RadialWheelItem
        {
            Label = "Clear All",
            Color = _actionColor,
            Enabled = !_build.IsEmpty
        };
        items[PlaceSlot] = new RadialWheelItem
        {
            Label = IsEditing ? "Apply" : IsAuthoringToken ? "Save Token" : "Place",
            Color = _placeColor
        };
        items[SaveTokenSlot] = IsAuthoringToken
            ? new RadialWheelItem { Label = "Clear Token", Color = _clearColor, Enabled = SavedTokens[_authoringToken] != null }
            : new RadialWheelItem { Label = "Save as Token", Color = _actionColor };

        for (int socket = 0; socket < _build.SocketCount; socket++)
        {
            Rune rune = _build.RuneIn(socket);
            items[SocketSlot(socket)] = new RadialWheelItem
            {
                Label = rune?.Name ?? "Empty",
                Color = rune != null ? RarityColors.Get(rune.Rarity) : _emptySocketColor
            };
        }

        return items.ToList();
    }

    private float[] BuildHoldSeconds()
    {
        float[] holdSeconds = new float[InscriptionSlots];
        holdSeconds[SaveFavoriteSlot] = NameFavoriteHoldSeconds;
        holdSeconds[ClearAllSlot] = ClearAllHoldSeconds;
        holdSeconds[SaveTokenSlot] = IsAuthoringToken ? ClearTokenHoldSeconds : 0f;

        for (int socket = 0; socket < _build.SocketCount; socket++)
        {
            holdSeconds[SocketSlot(socket)] = _build.RuneIn(socket) != null ? TierHoldSeconds : 0f;
        }

        return holdSeconds;
    }

    private void OnInscriptionHighlightChanged(int slot)
    {
        ShowInscriptionInfo(slot);
    }

    private void ShowInscriptionInfo(int slot)
    {
        if (IsEditing)
        {
            ShowEditCost();
        }
        else
        {
            ShowInscriptionCost(_build.ManaCost);
        }

        Inscription.TitleLabel.Text = _build.Spell.Name;

        int socket = SocketAt(slot);

        Inscription.DescriptionLabel.Text = socket >= 0
            ? _build.RuneIn(socket)?.Description ?? "Empty socket"
            : slot switch
            {
                PlaceSlot when IsEditing => "Rebuild this ritual with these runes.",
                SaveFavoriteSlot => "Save this build as a favorite.",
                ClearAllSlot => "Hold to remove every socketed rune.",
                PlaceSlot when IsAuthoringToken => $"Save this build to token {_authoringToken + 1}.",
                PlaceSlot => "Place this ritual.",
                SaveTokenSlot when IsAuthoringToken => "Hold to empty this token.",
                SaveTokenSlot => "Save this build as a token.",
                _ => ""
            };
    }

    private void ShowInscriptionCost(int cost)
    {
        SetCostText(Inscription.CostLabel, $"Cost: {cost} / Mana: {_economy.Mana}", cost > _economy.Mana);
    }

    private void OnInscriptionTapped(int slot)
    {
        int socket = SocketAt(slot);

        if (socket >= 0)
        {
            if (IsLockedForEditor(_build.RuneIn(socket)))
            {
                Inscription.DescriptionLabel.Text = "Only this ritual's owner can change a limited rune.";
                return;
            }

            _socketBeingAssigned = socket;
            ShowBucketRing();
            return;
        }

        switch (slot)
        {
            case PlaceSlot when IsEditing:
                ApplyEdit();
                break;

            case PlaceSlot when IsAuthoringToken:
                FinishToken(TokenFrom(_build.Spell, _build.Sockets));
                break;

            case PlaceSlot:
                EmitSignal(SignalName.Confirmed, _build.Spell, new Godot.Collections.Array<Rune>(_build.Runes));
                Close();
                break;

            case SaveFavoriteSlot:
                FavoriteLoadout existing = PlayerProfiles.Local.FindFavorite(_build.Spell, _build.Sockets);

                Inscription.DescriptionLabel.Text = existing != null
                    ? $"Already saved as \"{existing.Name}\"."
                    : $"Saved as \"{PlayerProfiles.Local.AddFavorite(FavoriteLoadout.DefaultName(_build.Spell, _build.Sockets), _build.Spell, _build.Sockets)}\".";
                break;

            case ClearAllSlot:
                Inscription.DescriptionLabel.Text = "Hold to clear every rune.";
                break;

            case SaveTokenSlot when IsAuthoringToken:
                Inscription.DescriptionLabel.Text = "Hold to empty this token.";
                break;

            case SaveTokenSlot:
                ShowTokenWheel(savesBuild: true);
                break;
        }
    }

    private void OnInscriptionHeld(int slot)
    {
        int socket = SocketAt(slot);

        if (socket >= 0)
        {
            if (IsLockedForEditor(_build.RuneIn(socket)))
            {
                Inscription.DescriptionLabel.Text = "Only this ritual's owner can change a limited rune.";
                return;
            }

            _socketBeingAssigned = socket;
            ShowTierWheel();
            return;
        }

        if (slot == ClearAllSlot)
        {
            for (int each = 0; each < _build.SocketCount; each++)
            {
                if (!IsLockedForEditor(_build.RuneIn(each)))
                {
                    _build.SetRune(each, null);
                }
            }

            Inscription.ReplaceItems(BuildInscriptionItems(), BuildHoldSeconds());
            ShowInscriptionInfo(slot);
        }
        else if (slot == SaveTokenSlot && IsAuthoringToken)
        {
            FinishToken(null);
        }
        else if (slot == SaveFavoriteSlot)
        {
            BeginNamingFavorite();
        }
    }

    private void BeginNamingFavorite()
    {
        FavoriteLoadout existing = PlayerProfiles.Local.FindFavorite(_build.Spell, _build.Sockets);

        if (existing != null)
        {
            Inscription.DescriptionLabel.Text = $"Already saved as \"{existing.Name}\".";
            return;
        }

        _favoriteNameField = new LineEdit
        {
            Text = FavoriteLoadout.DefaultName(_build.Spell, _build.Sockets),
            MaxLength = 32,
            CustomMinimumSize = new Vector2(320f, 0f)
        };
        Inscription.DescriptionLabel.AddSibling(_favoriteNameField);

        LineEdit field = _favoriteNameField;
        field.TextSubmitted += SubmitFavoriteName;
        field.GuiInput += @event =>
        {
            if (@event.IsActionPressed("ui_cancel"))
            {
                field.AcceptEvent();
                EndNamingFavorite();
                ShowInscriptionInfo(SaveFavoriteSlot);
            }
        };

        Inscription.AcceptsInput = false;
        field.GrabFocus();
        field.SelectAll();
        Inscription.DescriptionLabel.Text = "Type a name and press Enter. Escape cancels.";
    }

    private void SubmitFavoriteName(string text)
    {
        string name = text.StripEdges();
        string saved = PlayerProfiles.Local.AddFavorite(
            name == "" ? FavoriteLoadout.DefaultName(_build.Spell, _build.Sockets) : name, _build.Spell, _build.Sockets);

        EndNamingFavorite();
        Inscription.DescriptionLabel.Text = $"Saved as \"{saved}\".";
    }

    private void EndNamingFavorite()
    {
        if (_favoriteNameField == null)
        {
            return;
        }

        _favoriteNameField.QueueFree();
        _favoriteNameField = null;
        Inscription.AcceptsInput = true;
    }
}
