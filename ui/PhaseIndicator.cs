using Godot;
using System.Linq;

public partial class PhaseIndicator : Control
{
    [Export] public Label PhaseLabel { get; private set; }
    [Export] public Label GoldLabel { get; private set; }
    [Export] public RichTextLabel ReadyLabel { get; private set; }

    private static readonly Color ReadyColor = new Color(0.4f, 0.85f, 0.4f);
    private static readonly Color NotReadyColor = new Color(0.9f, 0.35f, 0.35f);

    // This level's match and economy, kept from _Ready rather than read through LevelContext.Current
    // each time - for a frame during a level switch, Current already points at the incoming level.
    // Null in the hub.
    private MatchState _match;
    private EconomyManager _economy;
    private string _shownReady;

    public override void _Ready()
    {
        _match = LevelContext.Current.Match;

        if (_match == null)
        {
            ReadyLabel.Visible = false;
            EventBus.Instance.InventoryChanged += RefreshHub;
            RefreshHub();
            return;
        }

        _economy = LevelContext.Current.Economy;
        EventBus.Instance.GamePhaseChanged += OnGamePhaseChanged;
        _economy.EconomyChanged += Refresh;
        Refresh();
    }

    public override void _ExitTree()
    {
        if (_match == null)
        {
            EventBus.Instance.InventoryChanged -= RefreshHub;
            return;
        }

        EventBus.Instance.GamePhaseChanged -= OnGamePhaseChanged;
        _economy.EconomyChanged -= Refresh;
    }

    // Polled rather than event-driven, since the countdown runs down continuously.
    public override void _Process(double delta)
    {
        if (_match != null)
        {
            RefreshReady();
        }
    }

    // Each player's name, green once they're ready and red until then, then the countdown once the
    // host has readied. Hidden in Combat, where there's nothing to ready up for. Names go in through
    // AddText, which never reads formatting tags, so a Steam name shows exactly as written.
    private void RefreshReady()
    {
        ReadyLabel.Visible = _match.CanReadyUp;

        if (!ReadyLabel.Visible)
        {
            return;
        }

        var players = NetworkSession.Instance.FilledSeats
            .OrderBy(seat => seat)
            .Select(seat => (Name: PlayerProfiles.Get(seat).DisplayName, Ready: _match.ReadyPlayers.Contains(seat)))
            .ToList();
        int? countdown = _match.ReadyCountdown.HasValue ? Mathf.CeilToInt(_match.ReadyCountdown.Value) : null;
        string shown = string.Join("\n", players) + countdown;

        if (shown == _shownReady)
        {
            return;
        }

        _shownReady = shown;
        ReadyLabel.Clear();

        foreach ((string name, bool ready) in players)
        {
            ReadyLabel.PushColor(ready ? ReadyColor : NotReadyColor);
            ReadyLabel.AddText($"{(ready ? "✓" : "✗")} {name}");
            ReadyLabel.Pop();
            ReadyLabel.AddText("  ");
        }

        if (countdown.HasValue)
        {
            ReadyLabel.AddText($"{countdown}s");
        }
    }

    private void OnGamePhaseChanged(GamePhase phase) => Refresh();

    private void Refresh()
    {
        GamePhase phase = _match.Phase;
        string phaseText = phase switch
        {
            GamePhase.Planning => "Planning Phase",
            GamePhase.Build => "Build Phase",
            GamePhase.Combat => "Combat Phase",
            GamePhase.PostGame => "Post-Game",
            _ => phase.ToString()
        };

        PhaseLabel.Text = $"Wave {DisplayedWave}/{_match.WaveCount} — {phaseText} — Mana: {_economy.Mana} | Build Capacity: {_economy.CapacityUsed}/{_economy.MaxCapacity}";

        int totalGold = PlayerProfiles.Local.Data.Gold + _economy.GoldEarned;
        GoldLabel.Text = $"Gold: {totalGold}";
    }

    // The wave being fought, or in Planning and Build the one coming next.
    private int DisplayedWave => _match.Phase is GamePhase.Combat or GamePhase.PostGame
        ? _match.WavesStarted
        : Mathf.Min(_match.WavesStarted + 1, _match.WaveCount);

    // The hub has no match, so no mana or capacity to run out of; gold is only what's in the profile.
    private void RefreshHub()
    {
        PhaseLabel.Text = "The Hub — Mana: ∞ | Build Capacity: ∞";
        GoldLabel.Text = $"Gold: {PlayerProfiles.Local.Data.Gold}";
    }
}
