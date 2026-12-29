using Godot;
using System.Collections.Generic;

// design_reference.md's rune trap (Characters, Elementalist). Draws a circle at the Elementalist's feet
// in the active element, which it keeps. An enemy stepping onto it springs it, and Fuse later it goes
// off under everything still inside. MaxTraps can wait at once - with one more, the oldest is sprung
// unless another goes first. One going off springs any it touches. The Elementalist's own machine runs
// the traps; the rest only draw them.
public partial class RuneTrapAbility : Ability
{
    [Export] public override float BaseCooldown { get; protected set; } = 8f;
    [Export] public int MaxTraps { get; private set; } = 2;
    // How long one trap too many may wait before the oldest is sprung - long enough for a trap drawn
    // under an enemy to go off without costing another.
    [Export] public float OverLimitGrace { get; private set; } = 1f;
    [Export] public float Radius { get; private set; } = 5f;
    [Export] public float Fuse { get; private set; } = 1f;
    // How long after a trap goes off the ones touching it follow.
    [Export] public float ChainFuse { get; private set; } = 0.5f;
    // Of the staff's damage, to each enemy caught.
    [Export] public float DamageMultiplier { get; private set; } = 2f;
    [Export] public float AilmentDuration { get; private set; } = 6f;
    // How far above or below the circle an enemy still counts as on it.
    [Export] public float HeightReach { get; private set; } = 2f;
    [Export] public float KillLaunchImpulse { get; private set; } = 250f;

    [Export] public PackedScene TrapScene { get; private set; }
    // Each an IImpactVisual.
    [Export] public PackedScene FireBurst { get; private set; }
    [Export] public PackedScene WaterBurst { get; private set; }
    [Export] public PackedScene ColdBurst { get; private set; }
    // An ArcVisual, dropped on each enemy caught.
    [Export] public PackedScene LightningBolt { get; private set; }
    [Export] public float LightningBoltHeight { get; private set; } = 10f;
    // A SwirlVortex.
    [Export] public PackedScene WindBurst { get; private set; }
    [Export] public int WindBurstCount { get; private set; } = 2;

    private const float CheckInterval = 0.1f;
    private const float GroundSearchRise = 0.5f;
    private const float GroundSearchDepth = 50f;

    public override string DisplayName => "Rune Trap";
    public override string Description => "Draw a rune in the staff's element. It goes off a second after an enemy steps on it.";

    private Elementalist Wielder => (Elementalist)Character;

    // A trap's gear bonuses are settled when it's drawn.
    private sealed class LaidTrap
    {
        public int Id { get; init; }
        public float Damage { get; init; }
        public float AilmentDuration { get; init; }
        public float FuseRemaining { get; set; }
        public bool IsSprung { get; set; }
    }

    // Oldest first. Only on the Elementalist's own machine.
    private readonly List<LaidTrap> _laid = new();
    // On every machine.
    private readonly Dictionary<int, RuneTrap> _traps = new();

    private int _nextId;
    private float _checkTimer;
    private float _overLimitTime;
    private Vector3 _ground;

    protected override bool CanActivate() => TryFindGround(out _ground);

    protected override void Activate()
    {
        LaidTrap laid = new()
        {
            Id = _nextId++,
            Damage = ScaledDamage(Character.AttackDamage * DamageMultiplier),
            AilmentDuration = ScaledDuration(AilmentDuration)
        };

        _laid.Add(laid);
        Rpc(MethodName.DrawTrap, laid.Id, (int)Wielder.Element, _ground, Character.GlobalRotation.Y, ScaledArea(Radius));
        StartCooldown();
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);

        _checkTimer -= (float)delta;
        bool checking = _checkTimer <= 0f;

        if (checking)
        {
            _checkTimer = CheckInterval;
        }

        for (int i = _laid.Count - 1; i >= 0; i--)
        {
            LaidTrap laid = _laid[i];

            if (!laid.IsSprung)
            {
                if (checking && !TouchesSprung(laid) && EnemiesOn(_traps[laid.Id]).Count > 0)
                {
                    Spring(laid, Fuse);
                }

                continue;
            }

            laid.FuseRemaining -= (float)delta;

            if (laid.FuseRemaining <= 0f)
            {
                _laid.RemoveAt(i);
                GoOff(laid);
            }
        }

        EnforceLimit((float)delta);
    }

    // The traps lie in the level, not under this node, so they'd outlast the body that drew them.
    public override void _ExitTree()
    {
        foreach (RuneTrap trap in _traps.Values)
        {
            if (IsInstanceValid(trap))
            {
                trap.QueueFree();
            }
        }

        _traps.Clear();
        _laid.Clear();
    }

    // A sprung trap is already spent, so it doesn't count.
    private void EnforceLimit(float delta)
    {
        List<LaidTrap> waiting = _laid.FindAll(laid => !laid.IsSprung);

        if (waiting.Count <= MaxTraps)
        {
            _overLimitTime = 0f;
            return;
        }

        _overLimitTime += delta;

        if (_overLimitTime >= OverLimitGrace)
        {
            _overLimitTime = 0f;
            Spring(waiting[0], Fuse);
        }
    }

    private void Spring(LaidTrap laid, float fuse)
    {
        laid.IsSprung = true;
        laid.FuseRemaining = fuse;
        Rpc(MethodName.SpringTrap, laid.Id, fuse);
    }

    // One touching a trap that's about to go off waits for the chain to reach it.
    private bool TouchesSprung(LaidTrap laid) =>
        _laid.Exists(other => other.IsSprung && AreTouching(_traps[laid.Id], _traps[other.Id]));

    private bool AreTouching(RuneTrap a, RuneTrap b)
    {
        float reach = a.Radius + b.Radius;
        return GeometryUtils.FlatDistanceSquared(a.GlobalPosition, b.GlobalPosition) <= reach * reach
            && Mathf.Abs(a.GlobalPosition.Y - b.GlobalPosition.Y) <= HeightReach;
    }

    private void GoOff(LaidTrap laid)
    {
        RuneTrap trap = _traps[laid.Id];
        Tag element = trap.Element;
        Vector3 center = trap.GlobalPosition;
        List<Enemy> caught = EnemiesOn(trap);

        foreach (LaidTrap other in _laid)
        {
            if (!other.IsSprung && AreTouching(trap, _traps[other.Id]))
            {
                Spring(other, ChainFuse);
            }
        }

        Rpc(MethodName.BurstTrap, laid.Id, caught.ConvertAll(enemy => enemy.CenterMass).ToArray());

        foreach (Enemy enemy in caught)
        {
            Vector3 away = enemy.GlobalPosition - center;
            away.Y = 0f;
            Vector3 launch = (away.Normalized() + Vector3.Up).Normalized() * KillLaunchImpulse;
            Wielder.Strike(enemy, element, laid.Damage, laid.AilmentDuration, launch);
        }
    }

    private List<Enemy> EnemiesOn(RuneTrap trap) =>
        EnemyTargeting.FindAllWithinFlat(trap.GlobalPosition, trap.Radius,
            enemy => !enemy.IsDead && Mathf.Abs(enemy.GlobalPosition.Y - trap.GlobalPosition.Y) <= HeightReach);

    private bool TryFindGround(out Vector3 point)
    {
        Vector3 from = Character.GlobalPosition + Vector3.Up * GroundSearchRise;
        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(from, from + Vector3.Down * GroundSearchDepth, PhysicsLayers.World);
        Godot.Collections.Dictionary hit = Character.GetWorld3D().DirectSpaceState.IntersectRay(query);

        point = hit.Count > 0 ? (Vector3)hit["position"] : Vector3.Zero;
        return hit.Count > 0;
    }

    // These three run on every machine, the Elementalist's own included.
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void DrawTrap(int id, int element, Vector3 position, float yaw, float radius)
    {
        RuneTrap trap = TrapScene.Instantiate<RuneTrap>();
        LevelContext.Current.LevelRoot.AddChild(trap);
        trap.Draw((Tag)element, position, yaw, radius);
        _traps[id] = trap;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SpringTrap(int id, float fuse)
    {
        if (_traps.TryGetValue(id, out RuneTrap trap))
        {
            trap.Spring(fuse);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void BurstTrap(int id, Vector3[] caught)
    {
        if (!_traps.Remove(id, out RuneTrap trap))
        {
            return;
        }

        ShowBurst(trap.Element, trap.GlobalPosition, trap.Radius, caught);
        trap.QueueFree();
    }

    private void ShowBurst(Tag element, Vector3 position, float radius, Vector3[] caught)
    {
        switch (element)
        {
            case Tag.Lightning:
                // With nothing left inside, it still strikes the middle.
                foreach (Vector3 point in caught.Length > 0 ? caught : new[] { position })
                {
                    AddToLevel<ArcVisual>(LightningBolt).Show(point + Vector3.Up * LightningBoltHeight, point);
                }

                break;
            case Tag.Wind:
                for (int i = 0; i < WindBurstCount; i++)
                {
                    AddToLevel<SwirlVortex>(WindBurst).Show(position, radius, DamageTypeColors.Get(Tag.Wind));
                }

                break;
            default:
                PackedScene scene = element switch
                {
                    Tag.Fire => FireBurst,
                    Tag.Water => WaterBurst,
                    _ => ColdBurst
                };

                ((IImpactVisual)AddToLevel<Node3D>(scene)).Show(position, radius);
                break;
        }
    }

    private static T AddToLevel<T>(PackedScene scene) where T : Node3D
    {
        T node = scene.Instantiate<T>();
        LevelContext.Current.LevelRoot.AddChild(node);
        return node;
    }
}
