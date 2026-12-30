using Godot;
using System.Collections.Generic;

// design_reference.md's Detonate (Characters, Elementalist). A short channel, then every enemy within
// Radius carrying a Status explodes in its element, all at once, and every Status an explosion reaches
// is spent. Backing out, dying or the wave ending costs nothing; finishing with nothing marked still
// costs the cooldown.
public partial class DetonateAbility : Ability
{
    [Export] public override float BaseCooldown { get; protected set; } = 30f;
    [Export] public float ChannelDuration { get; private set; } = 1.5f;
    [Export] public float Radius { get; private set; } = 30f;
    [Export] public float ExplosionRadius { get; private set; } = 2f;
    // How far above or below its center an explosion reaches.
    [Export] public float HeightReach { get; private set; } = 2f;
    // Of the staff's damage, for each explosion.
    [Export] public float DamageMultiplier { get; private set; } = 1.5f;
    [Export] public float KillLaunchImpulse { get; private set; } = 250f;

    [Export] public PrismaticCharge Charge { get; private set; }
    // Each an IImpactVisual.
    [Export] public PackedScene FireBurst { get; private set; }
    [Export] public PackedScene WaterBurst { get; private set; }
    [Export] public PackedScene ColdBurst { get; private set; }
    // An ArcVisual.
    [Export] public PackedScene LightningBolt { get; private set; }
    [Export] public float LightningBoltHeight { get; private set; } = 6f;

    // How far below an enemy's center of mass to look for the ground it stood on.
    private const float GroundSearchDepth = 4f;

    public override string DisplayName => "Detonate";
    public override string Description => "After a short channel, every nearby enemy with a Status explodes in its element.";

    public override float ActiveFraction => _remaining / ChannelDuration;
    public override bool CanToggleOff => true;
    public override bool LocksOutOtherAbilities => IsActive;
    public override bool CapturesAttackInput => IsActive;

    private readonly record struct Explosion(Vector3 Center, Tag Element);

    private float _remaining;

    public override bool TryActivate()
    {
        if (IsActive)
        {
            EndChannel(detonated: false);
            return true;
        }

        return base.TryActivate();
    }

    protected override void Activate()
    {
        IsActive = true;
        _remaining = ChannelDuration;
        Rpc(MethodName.BeginCharge);
    }

    public override void CancelCapture()
    {
        CancelChannel();
    }

    public override void OnCharacterDied()
    {
        CancelChannel();
    }

    public override void OnBuildStarted()
    {
        CancelChannel();
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);

        if (!IsActive)
        {
            return;
        }

        _remaining -= (float)delta;

        if (_remaining <= 0f)
        {
            Detonate();
            EndChannel(detonated: true);
            StartCooldown();
        }
    }

    private void CancelChannel()
    {
        if (IsActive)
        {
            EndChannel(detonated: false);
        }
    }

    private void EndChannel(bool detonated)
    {
        IsActive = false;
        Rpc(MethodName.EndCharge, detonated);
    }

    // Every explosion is settled before any lands, so one can't spend a Status before its own enemy
    // has gone off.
    private void Detonate()
    {
        List<Explosion> explosions = new();

        foreach (Enemy enemy in LivingEnemiesWithin(Radius))
        {
            if (enemy.Status is Tag element)
            {
                explosions.Add(new Explosion(enemy.CenterMass, element));
            }
        }

        if (explosions.Count == 0)
        {
            return;
        }

        float radius = ScaledArea(ExplosionRadius);
        float damage = ScaledDamage(Character.AttackDamage * DamageMultiplier);

        // Out past Radius, for an unmarked enemy beside one at its edge.
        foreach (Enemy enemy in LivingEnemiesWithin(Radius + radius))
        {
            List<Explosion> reaching = explosions.FindAll(explosion => Reaches(explosion, enemy, radius));

            if (reaching.Count > 0)
            {
                HitWith(reaching, enemy, damage);
            }
        }

        Rpc(MethodName.ShowExplosions,
            explosions.ConvertAll(explosion => explosion.Center).ToArray(),
            explosions.ConvertAll(explosion => (int)explosion.Element).ToArray(),
            radius);
    }

    private List<Enemy> LivingEnemiesWithin(float radius) =>
        EnemyTargeting.FindAllWithinFlat(Character.GlobalPosition, radius, enemy => !enemy.IsDead);

    private bool Reaches(Explosion explosion, Enemy enemy, float radius) =>
        GeometryUtils.FlatDistanceSquared(explosion.Center, enemy.CenterMass) <= radius * radius
        && Mathf.Abs(explosion.Center.Y - enemy.CenterMass.Y) <= HeightReach;

    // One hit per explosion that reached it, each rolled to crit on its own.
    private void HitWith(List<Explosion> reaching, Enemy enemy, float damagePerExplosion)
    {
        enemy.RemoveStatus();

        foreach (Explosion explosion in reaching)
        {
            if (enemy.IsDead)
            {
                return;
            }

            DamagePacket rolled = Character.RollAttackDamage(enemy, damagePerExplosion);
            DamagePacket damage = new() { Source = rolled.Source, IsCrit = rolled.IsCrit };
            damage.AddElement(explosion.Element, rolled.Total);

            Vector3 away = enemy.CenterMass - explosion.Center;
            away.Y = 0f;

            enemy.TakeDamage(new Hit
            {
                Damage = damage,
                Attribution = Character.HitAttribution,
                Type = HitType.Unmarked,
                RagdollImpulse = (away.Normalized() + Vector3.Up).Normalized() * KillLaunchImpulse
            });
        }
    }

    // These three run on every machine, the Elementalist's own included.
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void BeginCharge()
    {
        Charge.Begin(ChannelDuration);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void EndCharge(bool detonated)
    {
        Charge.End(detonated);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ShowExplosions(Vector3[] centers, int[] elements, float radius)
    {
        for (int i = 0; i < centers.Length; i++)
        {
            ShowExplosion(centers[i], (Tag)elements[i], radius);
        }
    }

    private void ShowExplosion(Vector3 center, Tag element, float radius)
    {
        if (element == Tag.Lightning)
        {
            AddToLevel<ArcVisual>(LightningBolt).Show(center + Vector3.Up * LightningBoltHeight, center);
            return;
        }

        PackedScene scene = element switch
        {
            Tag.Fire => FireBurst,
            Tag.Water => WaterBurst,
            _ => ColdBurst
        };

        Vector3 ground = GeometryUtils.GroundBelow(Character, center, GroundSearchDepth);
        ((IImpactVisual)AddToLevel<Node3D>(scene)).Show(ground, radius);
    }

    private static T AddToLevel<T>(PackedScene scene) where T : Node3D
    {
        T node = scene.Instantiate<T>();
        LevelContext.Current.LevelRoot.AddChild(node);
        return node;
    }
}
