using Godot;
using System.Linq;

// Left by ScaldingZoneRune: steam that slows and scalds whatever stands in it - Water damage-over-time,
// which sets no Status, so it never feeds another reaction. A Ritual keeps at most MaxPerRitual; a new
// one ends that Ritual's oldest on every machine, which is why each has a name its copies share.
public partial class ScaldingZone : GroundEffect
{
    public const int MaxPerRitual = 2;

    private const string Group = "scalding_zones";

    private static readonly PackedScene _scene = GD.Load<PackedScene>("res://spells/effect_volumes/scalding_zone.tscn");
    private static int _nextId;

    private int _id;
    private Ritual _ritual;
    private float _damagePerSecond;
    private Attribution _attribution;

    // Host only, from the rune. slowPercent rides GroundEffect's Magnitude.
    public static void Spawn(Vector3 position, float radius, float duration, float slowPercent, float damagePerSecond, Attribution attribution)
    {
        Ritual ritual = attribution.Source as Ritual;

        if (ritual != null)
        {
            EndOldest(ritual);
        }

        ScaldingZone zone = _scene.Instantiate<ScaldingZone>();
        zone._id = _nextId++;
        zone.Name = $"ScaldingZone_{zone._id}";
        zone._ritual = ritual;
        zone._damagePerSecond = damagePerSecond;
        zone._attribution = attribution;
        zone.AddToGroup(Group);

        LevelContext.Current.LevelRoot.AddChild(zone);
        zone.Initialize(position, radius, duration, slowPercent);
        LevelContext.Current.SpellEffects.ShowVolume(_scene, position, radius, duration, zone.Name);
    }

    // Leaves room for the one about to arrive.
    private static void EndOldest(Ritual ritual)
    {
        var mine = LevelContext.Current.LevelRoot.GetTree().GetNodesInGroup(Group)
            .OfType<ScaldingZone>()
            .Where(zone => zone._ritual == ritual && !zone.IsQueuedForDeletion())
            .OrderBy(zone => zone._id)
            .ToList();

        for (int i = 0; i <= mine.Count - MaxPerRitual; i++)
        {
            mine[i].QueueFree();
            LevelContext.Current.SpellEffects.EndVolume(mine[i].Name);
        }
    }

    // The emitters spread over the whole patch, on the host's and on every copy. Each gets its own
    // copy of its process material - the scene's is shared by every patch.
    public override void Initialize(Vector3 position, float radius, float duration)
    {
        base.Initialize(position, radius, duration);

        foreach (GpuParticles3D emitter in GetChildren().OfType<GpuParticles3D>())
        {
            ParticleProcessMaterial material = (ParticleProcessMaterial)emitter.ProcessMaterial.Duplicate();
            material.EmissionRingRadius = radius * 0.9f;
            emitter.ProcessMaterial = material;
        }
    }

    protected override void OnTick(Enemy enemy)
    {
        enemy.ApplyDebuff(new ScaldedDebuff(Magnitude, EffectDuration));
        enemy.TakeDamage(new Hit
        {
            Damage = new DamagePacket { WaterDamage = _damagePerSecond * TickInterval },
            Attribution = _attribution,
            Type = HitType.DamageOverTime
        });
    }
}
