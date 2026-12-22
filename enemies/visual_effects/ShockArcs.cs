using Godot;

// Shock's look: jagged bolts flashing across the body in short pulses. Purely visual, so every machine
// draws its own.
public partial class ShockArcs : MeshInstance3D
{
    [Export] public int BoltsPerPulse { get; private set; } = 3;
    [Export] public int SegmentCount { get; private set; } = 8;
    [Export] public float PulseTime { get; private set; } = 0.14f;
    [Export] public float MinPause { get; private set; } = 0.15f;
    [Export] public float MaxPause { get; private set; } = 0.4f;
    // How often a bolt changes shape within a pulse.
    [Export] public float CrackleInterval { get; private set; } = 0.045f;
    // How far each kink strays, in meters.
    [Export] public float KinkSize { get; private set; } = 0.07f;
    [Export] public float CoreHalfWidth { get; private set; } = 0.012f;
    [Export] public float EdgeHalfWidth { get; private set; } = 0.035f;
    [Export] public Color CoreColor { get; private set; } = new(0.96f, 0.92f, 1f);
    [Export] public Color EdgeColor { get; private set; } = new(0.6f, 0.35f, 1f, 0.6f);

    // Around the body, in radians, and up it, as a share of its height.
    private const float MinSweep = 0.7f;
    private const float MaxSweep = 1.8f;
    private const float MaxStartHeight = 0.4f;
    private const float MaxClimb = 0.35f;
    // Against the body capsule's radius, so bolts sit just off the surface.
    private const float SurfaceOffset = 1.1f;

    private struct Bolt
    {
        public float StartAngle;
        public float EndAngle;
        public float StartHeight;
        public float EndHeight;
        public Vector3[] Points;
    }

    private readonly ImmediateMesh _arcMesh = new();

    private Bolt[] _bolts = [];
    private float _radius = 0.4f;
    private float _height = 1.8f;
    private float _timeLeft;
    private float _crackleTimeLeft;
    private bool _pulsing;

    public override void _Ready()
    {
        Mesh = _arcMesh;
        SetProcess(false);
    }

    public void FitTo(CapsuleShape3D capsule)
    {
        _radius = capsule.Radius * SurfaceOffset;
        _height = capsule.Height;
    }

    public void SetActive(bool active)
    {
        if (active == IsProcessing())
        {
            return;
        }

        SetProcess(active);
        _arcMesh.ClearSurfaces();
        _pulsing = false;
        _timeLeft = 0f;
    }

    public override void _Process(double delta)
    {
        _timeLeft -= (float)delta;

        if (_timeLeft <= 0f)
        {
            if (_pulsing)
            {
                EndPulse();
            }
            else
            {
                StartPulse();
            }
        }

        if (!_pulsing)
        {
            return;
        }

        _crackleTimeLeft -= (float)delta;

        if (_crackleTimeLeft <= 0f)
        {
            _crackleTimeLeft = CrackleInterval;
            KinkBolts();
        }

        DrawBolts();
    }

    private void StartPulse()
    {
        _pulsing = true;
        _timeLeft = PulseTime;
        _crackleTimeLeft = 0f;
        _bolts = new Bolt[BoltsPerPulse];

        for (int i = 0; i < _bolts.Length; i++)
        {
            float startAngle = RandomRange(0f, Mathf.Tau);
            float sweep = RandomRange(MinSweep, MaxSweep) * (GD.Randf() < 0.5f ? -1f : 1f);
            float startHeight = RandomRange(-MaxStartHeight, MaxStartHeight);
            float endHeight = startHeight + RandomRange(-MaxClimb, MaxClimb);

            _bolts[i] = new Bolt
            {
                StartAngle = startAngle,
                EndAngle = startAngle + sweep,
                StartHeight = startHeight * _height,
                EndHeight = Mathf.Clamp(endHeight, -MaxStartHeight, MaxStartHeight) * _height,
                Points = new Vector3[SegmentCount + 1]
            };
        }
    }

    private void EndPulse()
    {
        _pulsing = false;
        _timeLeft = RandomRange(MinPause, MaxPause);
        _arcMesh.ClearSurfaces();
    }

    // Keeps each bolt's ends where they are and moves everything between.
    private void KinkBolts()
    {
        foreach (Bolt bolt in _bolts)
        {
            for (int i = 0; i <= SegmentCount; i++)
            {
                float t = (float)i / SegmentCount;
                float kink = i == 0 || i == SegmentCount ? 0f : KinkSize;
                float angle = Mathf.Lerp(bolt.StartAngle, bolt.EndAngle, t) + RandomRange(-kink, kink) / _radius;
                float height = Mathf.Lerp(bolt.StartHeight, bolt.EndHeight, t) + RandomRange(-kink, kink);
                float radius = _radius + RandomRange(0f, kink);

                bolt.Points[i] = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            }
        }
    }

    // Every edge before any core, since later triangles draw over earlier ones.
    private void DrawBolts()
    {
        _arcMesh.ClearSurfaces();
        Camera3D camera = GetViewport().GetCamera3D();

        if (camera == null || _bolts.Length == 0)
        {
            return;
        }

        Vector3 cameraPosition = ToLocal(camera.GlobalPosition);
        float fade = Mathf.Clamp(_timeLeft / PulseTime * 2f, 0f, 1f);

        _arcMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);

        foreach (Bolt bolt in _bolts)
        {
            AddRibbon(bolt.Points, cameraPosition, EdgeHalfWidth, EdgeColor with { A = EdgeColor.A * fade });
        }

        foreach (Bolt bolt in _bolts)
        {
            AddRibbon(bolt.Points, cameraPosition, CoreHalfWidth, CoreColor with { A = CoreColor.A * fade });
        }

        _arcMesh.SurfaceEnd();
    }

    // Turned to face the camera, narrowing to a point at both ends.
    private void AddRibbon(Vector3[] points, Vector3 cameraPosition, float halfWidth, Color color)
    {
        int last = points.Length - 1;
        Vector3 previousSide = Vector3.Zero;

        for (int i = 0; i <= last; i++)
        {
            Vector3 along = points[Mathf.Min(i + 1, last)] - points[Mathf.Max(i - 1, 0)];
            Vector3 side = along.Cross(cameraPosition - points[i]).Normalized();
            side *= halfWidth * Mathf.Sin(Mathf.Pi * i / last);

            if (i > 0)
            {
                Vector3 from = points[i - 1];
                Vector3 to = points[i];
                AddTriangle(from + previousSide, from - previousSide, to + side, color);
                AddTriangle(to + side, from - previousSide, to - side, color);
            }

            previousSide = side;
        }
    }

    private void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        _arcMesh.SurfaceSetColor(color);
        _arcMesh.SurfaceAddVertex(a);
        _arcMesh.SurfaceSetColor(color);
        _arcMesh.SurfaceAddVertex(b);
        _arcMesh.SurfaceSetColor(color);
        _arcMesh.SurfaceAddVertex(c);
    }

    private static float RandomRange(float from, float to) => (float)GD.RandRange(from, to);
}
