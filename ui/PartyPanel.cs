using Godot;
using System.Linq;

// The pause menu's Party section: who's in the session, and the ways in and out of it - the host's
// Invite Friends (in the hub, with Steam) and a joiner's Leave Session. Hidden while
// there's nobody else to list and no way to invite anyone.
public partial class PartyPanel : PanelContainer
{
    private VBoxContainer _rows;
    private Button _inviteButton;
    private Button _leaveButton;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(320f, 0f);

        VBoxContainer content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 8);
        AddChild(content);

        content.AddChild(new Label { Text = "Party", HorizontalAlignment = HorizontalAlignment.Center });

        _rows = new VBoxContainer();
        content.AddChild(_rows);

        _inviteButton = new Button { Text = "Invite Friends" };
        _inviteButton.Pressed += SteamService.Instance.InviteFriends;
        content.AddChild(_inviteButton);

        _leaveButton = new Button { Text = "Leave Session" };
        _leaveButton.Pressed += LeaveSession;
        content.AddChild(_leaveButton);

        NetworkSession.Instance.SeatsChanged += OnPartyChanged;
        EventBus.Instance.InventoryChanged += OnPartyChanged;
    }

    public override void _ExitTree()
    {
        NetworkSession.Instance.SeatsChanged -= OnPartyChanged;
        EventBus.Instance.InventoryChanged -= OnPartyChanged;
    }

    // A name arrives with its player's gear, which raises InventoryChanged.
    private void OnPartyChanged()
    {
        if (GetParent<Control>().IsVisibleInTree())
        {
            Refresh();
        }
    }

    public void Refresh()
    {
        NetworkSession session = NetworkSession.Instance;
        bool isHost = session.IsHost;
        bool canInvite = isHost && SteamService.Instance.IsAvailable && LevelContext.Current?.Match == null;
        Visible = canInvite || !session.IsOffline;

        if (!Visible)
        {
            return;
        }

        _inviteButton.Visible = canInvite;
        _leaveButton.Visible = !isHost;

        foreach (Node row in _rows.GetChildren())
        {
            _rows.RemoveChild(row);
            row.QueueFree();
        }

        foreach (PlayerId seat in session.FilledSeats.OrderBy(seat => seat))
        {
            AddRow(seat);
        }
    }

    private void AddRow(PlayerId seat)
    {
        string host = seat == PlayerProfiles.HostId ? " (host)" : "";
        _rows.AddChild(new Label { Text = PlayerProfiles.Get(seat).DisplayName + host });
    }

    private void LeaveSession()
    {
        UiPanelStack.CloseAll();
        NetworkSession.Instance.LeaveSession(LevelLoader.Instance.LoadHub);
    }
}
