using Godot;
using System.Collections.Generic;

// design_reference.md's Harvest (Characters). Pulls the Status off every enemy within Radius, converting each into
// Shield and gauge charge. Shield is granted as a share of the Soldier's own maximum, so with no
// Shield gear it still charges the gauge but grants nothing. The gauge remembers how much of each
// element fed it, since Overdrive - which shares this slot - splits its damage in those proportions.
public partial class HarvestAbility : Ability
{
    [Export] public override float BaseCooldown { get; protected set; } = 8f;
    [Export] public float Radius { get; private set; } = 20f;
    [Export] public float ChargePerStatus { get; private set; } = 0.04f;
    [Export] public float MaxChargePerCast { get; private set; } = 0.25f;
    // Both fractions of the Soldier's maximum Shield.
    [Export] public float ShieldPerStatus { get; private set; } = 0.05f;
    [Export] public float MaxShieldPerCast { get; private set; } = 0.25f;
    [Export] public PackedScene WispScene { get; private set; }
    // Past this many enemies stripped, the wisps are spread across them rather than one each.
    [Export] public int MaxWisps { get; private set; } = 16;

    // Charge is built from floats, so a gauge that should be full can land a hair under.
    private const float FullChargeTolerance = 0.001f;

    public override string DisplayName => "Overcharge";
    public override string Description => "Strips elemental Status off nearby enemies for Shield and charge. Hold with a full gauge to spend it on piercing elemental shots.";

    public override float? GaugeFraction => State.HarvestCharge;
    public override Tag? GaugeElement => DominantChargeElement();

    public bool IsGaugeFull => State.HarvestCharge >= 1f - FullChargeTolerance;

    // The gauge lives on the player's level state, so it survives the body being swapped.
    private PlayerLevelState State => Character.LevelState;

    protected override void Activate()
    {
        List<Vector3> wispOrigins = new List<Vector3>();
        List<int> wispElements = new List<int>();
        Dictionary<Tag, int> stripped = StripNearbyStatuses(wispOrigins, wispElements, out int strippedCount);

        if (strippedCount > 0)
        {
            Character.GrantShield(Character.MaxShield * Mathf.Min(strippedCount * ShieldPerStatus, MaxShieldPerCast));
            AddCharge(stripped, strippedCount);
            SendWisps(wispOrigins, wispElements);
        }

        StartCooldown();
    }

    // Picked evenly through the list once there are more than MaxWisps, so a capped harvest still
    // draws from across the whole crowd.
    private void SendWisps(List<Vector3> origins, List<int> elements)
    {
        int count = Mathf.Min(origins.Count, MaxWisps);
        Vector3[] from = new Vector3[count];
        int[] fromElements = new int[count];

        for (int i = 0; i < count; i++)
        {
            int source = i * origins.Count / count;
            from[i] = origins[source];
            fromElements[i] = elements[source];
        }

        Rpc(MethodName.ShowWisps, from, fromElements);
    }

    // On every machine, the Soldier's own included.
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ShowWisps(Vector3[] origins, int[] elements)
    {
        for (int i = 0; i < origins.Length; i++)
        {
            HarvestWisp wisp = WispScene.Instantiate<HarvestWisp>();
            LevelContext.Current.LevelRoot.AddChild(wisp);
            wisp.Launch(origins[i], Character, (Tag)elements[i]);
        }
    }

    // Empties a full gauge, handing back each element's share of it and whichever fed it most.
    public bool TryConsumeFullGauge(out Dictionary<Tag, float> shares, out Tag? dominantElement)
    {
        shares = null;
        dominantElement = null;

        if (!IsGaugeFull)
        {
            return false;
        }

        dominantElement = DominantChargeElement();
        shares = new Dictionary<Tag, float>();

        foreach (KeyValuePair<Tag, float> entry in State.HarvestChargeByElement)
        {
            shares[entry.Key] = entry.Value / State.HarvestCharge;
        }

        ResetGauge();
        return true;
    }

    // Also records where each Status came from and its element, for the wisps.
    private Dictionary<Tag, int> StripNearbyStatuses(List<Vector3> wispOrigins, List<int> wispElements, out int strippedCount)
    {
        Dictionary<Tag, int> stripped = new Dictionary<Tag, int>();
        strippedCount = 0;

        Vector3 origin = Character.GlobalPosition;
        float radius = ScaledArea(Radius);
        float radiusSquared = radius * radius;

        foreach (Enemy enemy in LevelContext.Current.Enemies.Active)
        {
            if (enemy.GlobalPosition.DistanceSquaredTo(origin) > radiusSquared)
            {
                continue;
            }

            Tag? status = enemy.RemoveStatus();
            if (status.HasValue)
            {
                stripped[status.Value] = stripped.GetValueOrDefault(status.Value) + 1;
                strippedCount++;
                wispOrigins.Add(enemy.CenterMass);
                wispElements.Add((int)status.Value);
            }
        }

        return stripped;
    }

    // A cast capped by the per-cast limit or the gauge's ceiling keeps its element proportions -
    // each element's share is scaled down together rather than whichever came first filling it.
    private void AddCharge(Dictionary<Tag, int> stripped, int strippedCount)
    {
        float castCharge = Mathf.Min(Mathf.Min(strippedCount * ChargePerStatus, MaxChargePerCast), 1f - State.HarvestCharge);
        if (castCharge <= 0f)
        {
            return;
        }

        foreach (KeyValuePair<Tag, int> entry in stripped)
        {
            float share = castCharge * entry.Value / strippedCount;
            State.HarvestChargeByElement[entry.Key] = State.HarvestChargeByElement.GetValueOrDefault(entry.Key) + share;
        }

        State.HarvestCharge += castCharge;
    }

    // Fills the gauge as if every point came from element. For the debug key.
    public void FillGauge(Tag element)
    {
        ResetGauge();
        State.HarvestChargeByElement[element] = 1f;
        State.HarvestCharge = 1f;
    }

    private void ResetGauge()
    {
        State.HarvestCharge = 0f;
        State.HarvestChargeByElement.Clear();
    }

    private Tag? DominantChargeElement()
    {
        Tag? dominant = null;
        float best = 0f;

        foreach (KeyValuePair<Tag, float> entry in State.HarvestChargeByElement)
        {
            if (entry.Value > best)
            {
                best = entry.Value;
                dominant = entry.Key;
            }
        }

        return dominant;
    }
}
