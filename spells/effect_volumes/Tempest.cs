using Godot;
using System.Collections.Generic;
using System.Linq;

// A storm that stays in one spot, holding aloft everyone inside it who's light enough and slowing the
// rest, until it runs out and drops them.
public partial class Tempest : Bombardment
{
    // Radians per second.
    [Export] public float OrbitSpeed { get; private set; } = 1.6f;
    // Of the storm's radius. Nobody is held closer in, which keeps the eye clear.
    [Export] public float InnerOrbit { get; private set; } = 0.35f;
    [Export] public float OuterOrbit { get; private set; } = 0.75f;
    [Export] public float LowestHeight { get; private set; } = 0.6f;
    [Export] public float HighestHeight { get; private set; } = 2f;
    [Export] public float RiseTime { get; private set; } = 1f;
    // How long the storm takes to form, and to come apart before it drops everyone.
    [Export] public float GatherTime { get; private set; } = 0.8f;
    [Export] public float LoosenTime { get; private set; } = 0.6f;
    [Export] public float InfuseTime { get; private set; } = 0.5f;

    // Renewed as it lapses, so it ends soon after an enemy walks out.
    private const float SlowDuration = 0.5f;

    // Steps that scatter slots evenly over distance and height without lining up.
    private const float DistanceStep = 0.7549f;
    private const float HeightStep = 0.5698f;

    private List<MeshInstance3D> _winds;
    private EnemyCarrier _carrier;
    private WindInfusion _infusion;
    private float _heavySlow;
    private float _radius;

    public override void _Ready()
    {
        base._Ready();
        _winds = Footprint.GetChildren().OfType<MeshInstance3D>().ToList();
        SetWinds("gathered", 0f);
    }

    public override void Initialize(Vector3 position, float radius, float duration, SpellCastContext context)
    {
        base.Initialize(position, radius, duration, context);

        CarryCastData carry = context.Bombardment.Carry;
        _radius = radius;
        _heavySlow = carry.HeavySlow;
        _infusion = new WindInfusion(context.Infusion?.Share ?? 0f);
        _carrier = new EnemyCarrier(carry, OrbitSpeed, RiseTime, radius, PlaceFor);
    }

    public override void _Process(double delta)
    {
        SetWinds("gathered", Mathf.Clamp(Elapsed / GatherTime, 0f, 1f));
        SetWinds("loosened", Mathf.Clamp(1f - Remaining / LoosenTime, 0f, 1f));
    }

    public override void _PhysicsProcess(double delta)
    {
        // Copies have no carrier.
        if (_carrier != null)
        {
            HoldOccupants();
            _carrier.Move(GlobalPosition, (float)delta);
        }

        base._PhysicsProcess(delta);
    }

    protected override void OnTick(Enemy enemy)
    {
        // Read first, since the hit itself may change it.
        Tag? statusBefore = enemy.Status;
        enemy.TakeDamage(SpellHit.CreateHit(_infusion.Apply(DamagePerTick), Vector3.Zero));

        if (_infusion.TryPickUp(statusBefore))
        {
            Infuse(_infusion.Element.Value);
            LevelContext.Current.SpellEffects.InfuseVolume(this, _infusion.Element.Value);
        }
    }

    protected override void OnEnded()
    {
        _carrier?.ReleaseAll();
    }

    // On every machine: the host's storm when it picks the element up, each copy when told.
    public void Infuse(Tag element)
    {
        SetWinds("infusion_color", DamageTypeColors.Get(element));
        CreateTween().TweenMethod(Callable.From<float>(amount => SetWinds("infused", amount)), 0f, 1f, InfuseTime);
    }

    private void HoldOccupants()
    {
        foreach (Enemy enemy in Occupants)
        {
            if (!IsInstanceValid(enemy) || enemy.IsDead)
            {
                continue;
            }

            if (!_carrier.IsTooHeavy(enemy))
            {
                _carrier.TryPickUp(enemy, GlobalPosition, Remaining);
            }
            else if (!enemy.HasDebuff(DebuffType.Windswept))
            {
                enemy.ApplyDebuff(new WindsweptDebuff(_heavySlow, SlowDuration));
            }
        }
    }

    private (float Distance, float Height) PlaceFor(int slot) => (
        _radius * Mathf.Lerp(InnerOrbit, OuterOrbit, Mathf.PosMod(slot * DistanceStep, 1f)),
        Mathf.Lerp(LowestHeight, HighestHeight, Mathf.PosMod(slot * HeightStep, 1f)));

    private void SetWinds(StringName parameter, Variant value)
    {
        foreach (MeshInstance3D wind in _winds)
        {
            wind.SetInstanceShaderParameter(parameter, value);
        }
    }
}
