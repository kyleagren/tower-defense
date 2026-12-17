using Godot;
using System.Collections.Generic;

// Hold Interact near a downed ally to stand them back up. The nearest marker in reach is the target -
// nothing to aim at, since hunting for a spot on the floor mid-fight is the last thing a player needs.
// While one is in reach, Interact does nothing else (HasTarget, read by the other interactors). The
// hold is timed on the reviver's machine; the downed player's own machine stands them up.
public partial class ReviveInteractor : Node, IFieldHintSource
{
    private Sentinel _sentinel;
    private Sentinel _target;
    private float _heldFor;

    public bool HasTarget => _target != null;

    public override void _Ready()
    {
        _sentinel = (Sentinel)GetParent();
    }

    public void AddHints(List<Hint> hints)
    {
        if (_target != null)
        {
            hints.Add(new Hint("interact", "Revive", Hold: true));
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        Sentinel target = _sentinel.CanAct ? NearestDownedAlly() : null;

        if (target != _target)
        {
            StopHolding();
            _target = target;
        }

        if (_target == null)
        {
            return;
        }

        if (!Input.IsActionPressed("interact") || InputChords.AbilityModifierHeld || UiPanelStack.AnyOpen)
        {
            StopHolding();
            return;
        }

        if (_heldFor == 0f)
        {
            _target.SetBeingRevived(true);
        }

        _heldFor += (float)delta;
        HoldProgress.Set("interact", _heldFor / GameRules.ReviveHoldSeconds);

        if (_heldFor >= GameRules.ReviveHoldSeconds)
        {
            _target.Revive();
            _heldFor = 0f;
            HoldProgress.Clear("interact");
        }
    }

    private void StopHolding()
    {
        if (_heldFor > 0f && IsInstanceValid(_target))
        {
            _target.SetBeingRevived(false);
        }

        _heldFor = 0f;
        HoldProgress.Clear("interact");
    }

    private Sentinel NearestDownedAlly()
    {
        Sentinel nearest = null;
        float nearestDistance = GameRules.ReviveReach;

        foreach (Sentinel sentinel in LevelContext.Current.Sentinels.Values)
        {
            if (sentinel == _sentinel || !sentinel.IsDead)
            {
                continue;
            }

            float distance = sentinel.GlobalPosition.DistanceTo(_sentinel.GlobalPosition);

            if (distance <= nearestDistance)
            {
                nearest = sentinel;
                nearestDistance = distance;
            }
        }

        return nearest;
    }
}
