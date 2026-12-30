using Godot;

// design_reference.md's Empower (Characters, Elementalist). The staff's next shot is its element's
// empowered one. Waits until it's fired; the cooldown starts then.
public partial class EmpowerAbility : Ability
{
    [Export] public override float BaseCooldown { get; protected set; } = 12f;
    [Export] public float AilmentDuration { get; private set; } = 6f;

    public override string DisplayName => "Empower";
    public override string Description => "Your next staff shot is a far stronger version of its element. Press again to cancel.";

    public override bool CanToggleOff => IsActive;
    public override CrosshairShots? CrosshairShots => IsActive ? new CrosshairShots(CrosshairShotStyle.Row, 1, 1) : null;
    public override Color CrosshairCueColor => DamageTypeColors.Get(Wielder.Element);

    private Elementalist Wielder => (Elementalist)Character;

    public override bool TryActivate()
    {
        if (IsActive)
        {
            SetEmpowered(false);
            return true;
        }

        return base.TryActivate();
    }

    protected override void Activate()
    {
        SetEmpowered(true);
    }

    public ShotStats Spend(StaffAttack attack)
    {
        SetEmpowered(false);
        StartCooldown();

        return new ShotStats(true, ScaledDamage(Character.AttackDamage * attack.DamageMultiplier), ScaledArea(1f),
            ScaledDuration(AilmentDuration), ScaledDuration(attack.WhirlpoolDuration));
    }

    public override void OnCharacterDied()
    {
        SetEmpowered(false);
    }

    public override void OnBuildStarted()
    {
        SetEmpowered(false);
    }

    private void SetEmpowered(bool empowered)
    {
        IsActive = empowered;
        Wielder.SetEmpowered(empowered);
    }
}
