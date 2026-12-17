using Godot;
using System.Collections.Generic;

// Everything a player can do to the Ritual they're looking at - activate, edit, copy, repair and
// destroy (both held to confirm), inspect. The actions are named in the hint bar along the bottom of
// the screen; over the Ritual itself floats only a one-line detail: its repair cost, Recharging, or a
// notice.
public partial class RitualInteractor : LookInteractor, IFieldHintSource
{
    [Export] public float InteractionRange { get; private set; } = GameRules.RitualReach;
    [Export] public float RepairHoldDuration = 1f;
    [Export] public float DestroyHoldDuration = 1f;

    private const ulong NoticeMsec = 2000;

    private static readonly Color _unaffordableColor = new Color(1f, 0.3f, 0.3f);

    private float _repairHoldTime;
    private float _destroyHoldTime;

    private string _notice;
    private ulong _noticeUntilMsec;

    public Ritual RitualInView => Target as Ritual;

    // A short red line under the Ritual for something that just didn't work on it.
    public void ShowNotice(string text)
    {
        _notice = text;
        _noticeUntilMsec = Time.GetTicksMsec() + NoticeMsec;
    }

    // Nothing while placing or picking a token, whose own hints take the bar.
    public void AddHints(List<Hint> hints)
    {
        if (Target is not Ritual ritual
            || Character is Sentinel sentinel && (sentinel.RitualPlacer.IsPlacing || sentinel.TokenDeployer.IsPickModeActive))
        {
            return;
        }

        if (ritual.IsManual && ritual.Readiness.IsReady && !IsInteractReservedForRevive)
        {
            hints.Add(new Hint("interact", "Activate"));
        }

        if (LevelContext.Current.IsBuildTime)
        {
            hints.Add(new Hint("open_build_menu", "Edit", Hold: true));
            hints.Add(new Hint("copy_ritual", "Copy"));
            hints.Add(new Hint("copy_ritual", "Edit Copy", Hold: true));
        }

        if (ritual.Health.RepairCost > 0)
        {
            hints.Add(new Hint("repair_ritual", "Repair", Hold: true));
        }

        hints.Add(new Hint("destroy_ritual", "Destroy", Hold: true));
        hints.Add(new Hint("advanced_tooltip", "Inspect", Hold: true));
    }

    protected override uint CollisionMask => PhysicsLayers.RitualHitbox;
    protected override float Range => InteractionRange;

    // The raycast reports the Ritual's StaticBody3D child, not the Ritual itself.
    protected override Node3D ResolveTarget(Node3D collider) => collider?.GetParent() as Ritual;

    // Looking away mid-hold cancels either action.
    protected override void OnTargetChanged(Node3D target)
    {
        _repairHoldTime = 0f;
        _destroyHoldTime = 0f;
        _notice = null;
        ReportHoldProgress();
    }

    protected override void UpdateTarget(Node3D target, float delta)
    {
        TickHolds((Ritual)target, delta);
        ReportHoldProgress();
    }

    private void TickHolds(Ritual ritual, float delta)
    {
        // D-pad up is also token 2 while R1 is held.
        if (InputChords.TokenModifierHeld)
        {
            _repairHoldTime = 0f;
            _destroyHoldTime = 0f;
            return;
        }

        if (Input.IsActionPressed("destroy_ritual"))
        {
            _repairHoldTime = 0f;
            _destroyHoldTime += delta;

            if (_destroyHoldTime >= DestroyHoldDuration)
            {
                ClearTarget();
                ritual.Health.Destroy();
            }

            return;
        }

        _destroyHoldTime = 0f;

        if (Input.IsActionPressed("repair_ritual"))
        {
            _repairHoldTime += delta;

            if (_repairHoldTime >= RepairHoldDuration)
            {
                _repairHoldTime = 0f;
                ritual.Health.Repair();
            }

            return;
        }

        _repairHoldTime = 0f;
    }

    // For the hint bar's chips to fill.
    private void ReportHoldProgress()
    {
        HoldProgress.Set("destroy_ritual", _destroyHoldTime / DestroyHoldDuration);
        HoldProgress.Set("repair_ritual", _repairHoldTime / RepairHoldDuration);
    }

    // A notice first, then Recharging, then the repair cost - only while there's something to repair.
    protected override (string Text, Color Color) BuildPromptDetail(Node3D target)
    {
        if (_notice != null && Time.GetTicksMsec() < _noticeUntilMsec)
        {
            return (_notice, _unaffordableColor);
        }

        Ritual ritual = (Ritual)target;

        if (ritual.IsManual && !ritual.Readiness.IsReady)
        {
            return ("Recharging", Colors.White);
        }

        int cost = ritual.Health.RepairCost;

        if (cost <= 0)
        {
            return (null, Colors.White);
        }

        if (LevelContext.Current.IsBuildTime)
        {
            return ("Repair: Free", Colors.White);
        }

        Color color = LevelContext.Current.Economy.CanAffordMana(cost) ? Colors.White : _unaffordableColor;
        return ($"Repair: {cost} Mana", color);
    }

    // Manual activation: a press, not a hold, since firing it is the whole point of walking over.
    public override void _UnhandledInput(InputEvent @event)
    {
        if (Target is Ritual ritual && ritual.IsManual && !IsInteractReservedForRevive
            && InputChords.IsPressedWithoutAbilityModifier(@event, "interact"))
        {
            ritual.Activate();
            GetViewport().SetInputAsHandled();
        }
    }

    protected override string BuildPromptText(Node3D target) => "";

    private bool IsInteractReservedForRevive => Character is Sentinel { ReviveInteractor.HasTarget: true };
}
