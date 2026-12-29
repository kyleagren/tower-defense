using Godot;

[GlobalClass]
[SaveTag("staff")]
public partial class Staff : Weapon
{
    [Export] public override float BaseAttackSpeed { get; protected set; } = 1.25f;

    public override void RollBaseStats(Rarity rarity)
    {
        BaseAttackDamage = WeaponBaseStats.GetStaffDamage(rarity);
    }
}
