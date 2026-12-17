using Godot;

// Center-screen countdown, or who's reviving them, and the skip prompt while the local Sentinel is dead. Polled rather than
// event-driven, like AbilityBar: the countdown is a continuous quantity with no "changed" signal.
public partial class RespawnOverlay : Control
{
    [Export] public Label CountdownLabel { get; private set; }
    [Export] public Label SkipLabel { get; private set; }

    private static readonly Color _unaffordableColor = new Color(1f, 0.3f, 0.3f);

    public override void _Ready()
    {
        Visible = false;
    }

    public override void _Process(double delta)
    {
        Sentinel sentinel = Sentinel.Local;
        Visible = sentinel != null && sentinel.IsDead;

        if (!Visible)
        {
            return;
        }

        int skipCost = sentinel.RespawnSkipCost;
        PlayerId reviver = sentinel.RevivingBy;

        CountdownLabel.Text = reviver == default
            ? $"Respawning in {Mathf.CeilToInt(sentinel.RespawnRemaining)}"
            : $"Being revived by {PlayerProfiles.Get(reviver).DisplayName}";
        SkipLabel.Text = $"Press {InputPromptHelper.GetPrompt("interact")} to respawn now ({skipCost} mana)";
        SkipLabel.Modulate = LevelContext.Current.Economy.CanAffordMana(skipCost) ? Colors.White : _unaffordableColor;
    }
}
