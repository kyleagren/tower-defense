using Godot;

// Ice Wall's own: it melts away after its duration if nobody breaks it. Its segments are hexagonal ice
// crystals with diamond tips, each a little different and flanked by smaller ones, on a patch of frost.
// It grows out of the ground and shatters when it goes, broken or melted.
public partial class IceWall : Wall
{
    private const int CrystalSides = 6;
    private const float HeightVariation = 0.12f;
    private const float MinLeanDegrees = 2f;
    private const float MaxLeanDegrees = 6f;
    private const int SideCrystals = 2;

    private static readonly PackedScene _shardsScene = GD.Load<PackedScene>("res://enemies/death_effects/ice_shards.tscn");
    private static readonly StandardMaterial3D _material = CreateMaterial();

    private static readonly StandardMaterial3D _frostMaterial = new()
    {
        AlbedoColor = new Color(0.9f, 0.97f, 1f, 0.35f),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };

    private float _durationRemaining;
    private bool _hasDuration;

    protected override Material SegmentMaterial => _material;

    private static StandardMaterial3D CreateMaterial()
    {
        Color cold = DamageTypeColors.Get(Tag.Cold);

        return new StandardMaterial3D
        {
            AlbedoColor = new Color(cold, 0.75f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.1f,
            RimEnabled = true,
            Rim = 0.6f,
            RimTint = 0.4f,
            ClearcoatEnabled = true,
            Clearcoat = 1f,
            ClearcoatRoughness = 0.1f,
            EmissionEnabled = true,
            Emission = cold,
            EmissionEnergyMultiplier = 0.25f
        };
    }

    // Seeded by where it stands, so every machine grows the same crystal.
    public static Mesh SegmentMesh(float width, Vector3 groundPosition)
    {
        RandomNumberGenerator random = SeededAt(groundPosition);
        return Crystal(width, 1f + random.RandfRange(-HeightVariation, HeightVariation));
    }

    private static Mesh Crystal(float width, float scale) =>
        CrystalMeshBuilder.PointedPrism(CrystalSides, width * 0.35f * scale, width * 1.3f * scale, width * 0.6f * scale);

    // A twist and lean on the main crystal, two smaller ones leaning out from its foot, and frost under it.
    protected override void AddSegmentVisualDetails(WallSegment segment, float width, RandomNumberGenerator random)
    {
        MeshInstance3D main = segment.BodyMesh;
        float lean = Mathf.DegToRad(random.RandfRange(MinLeanDegrees, MaxLeanDegrees));
        float leanToward = random.RandfRange(0f, Mathf.Tau);
        main.Rotation = new Vector3(lean * Mathf.Cos(leanToward), random.RandfRange(0f, Mathf.Tau), lean * Mathf.Sin(leanToward));

        for (int i = 0; i < SideCrystals; i++)
        {
            float angle = random.RandfRange(0f, Mathf.Tau);
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

            // Children of the main crystal, so they grow and lean with it.
            main.AddChild(new MeshInstance3D
            {
                Mesh = Crystal(width, random.RandfRange(0.35f, 0.55f)),
                MaterialOverride = _material,
                Position = outward * width * 0.3f,
                Basis = new Basis(new Vector3(outward.Z, 0f, -outward.X), Mathf.DegToRad(random.RandfRange(20f, 35f)))
            });
        }

        segment.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = width * 0.7f, BottomRadius = width * 0.7f, Height = 0.02f },
            MaterialOverride = _frostMaterial,
            Position = Vector3.Up * 0.02f
        });
    }

    protected override void OnInitialized(Vector3 start, Vector3 end, WallCastData data)
    {
        _hasDuration = data.WallDuration.Value > 0f;
        _durationRemaining = data.WallDuration.Value;
    }

    public override void _Process(double delta)
    {
        if (!_hasDuration)
        {
            return;
        }

        _durationRemaining -= (float)delta;
        if (_durationRemaining <= 0f)
        {
            _hasDuration = false;
            Expire();
        }
    }

    // Shatters rather than vanishing, broken or melted alike.
    public override void Break()
    {
        foreach (WallSegment segment in Segments)
        {
            if (IsInstanceValid(segment))
            {
                MeshInstance3D crystal = segment.BodyMesh;
                DeathParticles.Spawn(_shardsScene, crystal.GlobalTransform * crystal.GetAabb(), Vector3.Zero);
            }
        }

        base.Break();
    }
}
