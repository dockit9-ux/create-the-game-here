using Godot;

namespace EchoesOfTheRift.Validation;

/// <summary>
/// Faithful Godot C# port of Unity ProceduralRiftCreature.
/// This is a temporary validation blockout only, not production enemy art.
/// It is disabled by default and is never spawned by WorldBuilder.
/// </summary>
public partial class ProceduralRiftCreatureBlockout : Node3D
{
    private enum PrimitiveKind { Capsule, Sphere, Box }

    [Export] public bool Enabled { get; set; }
    [Export(PropertyHint.Range, "0,20,0.1")] public float SwaySpeed { get; set; } = 2.4f;
    [Export(PropertyHint.Range, "0,90,0.5")] public float SwayAmount { get; set; } = 7f;
    [Export] public Color ShellColor { get; set; } = new(.10f, .065f, .15f, 1);
    [Export] public Color GlowColor { get; set; } = new(.38f, .025f, .72f, 1);
    [Export] public bool HasWings { get; set; }
    [Export] public Vector3 VisualScale { get; set; } = Vector3.One;

    private Node3D? _body;
    private Node3D? _leftArm;
    private Node3D? _rightArm;
    private Node3D? _leftWing;
    private Node3D? _rightWing;
    private StandardMaterial3D? _darkMaterial;
    private StandardMaterial3D? _riftMaterial;

    public bool IsBuilt => _body is not null;

    public override void _Ready()
    {
        if (Enabled)
            BuildBlockout();
    }

    public void ConfigureVariant(Color shell, Color glow, Vector3 scale, bool flying)
    {
        ShellColor = shell;
        GlowColor = glow;
        VisualScale = new Vector3(
            Math.Max(.4f, scale.X),
            Math.Max(.4f, scale.Y),
            Math.Max(.4f, scale.Z));
        HasWings = flying;
    }

    /// <summary>Builds the old temporary blockout only when explicitly enabled.</summary>
    public void BuildBlockout()
    {
        if (!Enabled || _body is not null)
            return;

        _darkMaterial = CreateMaterial(ShellColor, Colors.Black);
        _riftMaterial = CreateMaterial(GlowColor, GlowColor);
        Scale = VisualScale;

        _body = Part("Rift Creature Body", PrimitiveKind.Capsule, this,
            new Vector3(0, 1, 0), new Vector3(.42f, .48f, .34f), _darkMaterial);

        Node3D head = Part("Rift Creature Head", PrimitiveKind.Sphere, _body,
            new Vector3(0, .72f, .04f), new Vector3(.34f, .31f, .30f), _darkMaterial);
        Part("Rift Eye Left", PrimitiveKind.Sphere, head,
            new Vector3(-.13f, .015f, .26f), Vector3.One * .07f, _riftMaterial);
        Part("Rift Eye Right", PrimitiveKind.Sphere, head,
            new Vector3(.13f, .015f, .26f), Vector3.One * .07f, _riftMaterial);
        Part("Left Horn", PrimitiveKind.Capsule, head,
            new Vector3(-.20f, .28f, -.01f), new Vector3(.075f, .24f, .075f),
            _riftMaterial, new Vector3(0, 0, -25));
        Part("Right Horn", PrimitiveKind.Capsule, head,
            new Vector3(.20f, .28f, -.01f), new Vector3(.075f, .24f, .075f),
            _riftMaterial, new Vector3(0, 0, 25));

        _leftArm = Part("Left Arm", PrimitiveKind.Capsule, _body,
            new Vector3(-.47f, .15f, 0), new Vector3(.15f, .36f, .15f),
            _darkMaterial, new Vector3(0, 0, -18));
        _rightArm = Part("Right Arm", PrimitiveKind.Capsule, _body,
            new Vector3(.47f, .15f, 0), new Vector3(.15f, .36f, .15f),
            _darkMaterial, new Vector3(0, 0, 18));
        Part("Left Rift Claw", PrimitiveKind.Sphere, _leftArm,
            new Vector3(0, -.48f, .02f), new Vector3(.14f, .13f, .13f), _riftMaterial);
        Part("Right Rift Claw", PrimitiveKind.Sphere, _rightArm,
            new Vector3(0, -.48f, .02f), new Vector3(.14f, .13f, .13f), _riftMaterial);
        Part("Left Leg", PrimitiveKind.Capsule, _body,
            new Vector3(-.19f, -.68f, 0), new Vector3(.16f, .35f, .16f), _darkMaterial);
        Part("Right Leg", PrimitiveKind.Capsule, _body,
            new Vector3(.19f, -.68f, 0), new Vector3(.16f, .35f, .16f), _darkMaterial);
        Part("Rift Core", PrimitiveKind.Sphere, _body,
            new Vector3(0, .15f, .31f), new Vector3(.18f, .21f, .07f), _riftMaterial);

        if (HasWings)
        {
            _leftWing = Part("Placeholder Wing Left", PrimitiveKind.Box, _body,
                new Vector3(-.58f, .28f, -.02f), new Vector3(.72f, .055f, .26f),
                _riftMaterial, new Vector3(0, 0, -18));
            _rightWing = Part("Placeholder Wing Right", PrimitiveKind.Box, _body,
                new Vector3(.58f, .28f, -.02f), new Vector3(.72f, .055f, .26f),
                _riftMaterial, new Vector3(0, 0, 18));
        }
    }

    public override void _Process(double delta)
    {
        if (_body is null)
            return;

        float time = (float)Time.GetTicksMsec() / 1000f;
        float sway = Mathf.Sin(time * SwaySpeed) * SwayAmount;
        _body.RotationDegrees = new Vector3(0, Mathf.Sin(time * .7f) * 8f, sway * .2f);
        if (_leftArm is not null)
            _leftArm.RotationDegrees = new Vector3(sway, 0, -18);
        if (_rightArm is not null)
            _rightArm.RotationDegrees = new Vector3(-sway, 0, 18);
        if (_leftWing is not null)
            _leftWing.RotationDegrees = new Vector3(0, 0, -18 - Mathf.Sin(time * 7f) * 24f);
        if (_rightWing is not null)
            _rightWing.RotationDegrees = new Vector3(0, 0, 18 + Mathf.Sin(time * 7f) * 24f);
    }

    private static Node3D Part(string partName, PrimitiveKind primitive, Node3D parent,
        Vector3 position, Vector3 scale, StandardMaterial3D material, Vector3 rotationDegrees = default)
    {
        var part = new MeshInstance3D
        {
            Name = partName,
            Position = position,
            Scale = scale,
            RotationDegrees = rotationDegrees,
            Mesh = primitive switch
            {
                PrimitiveKind.Capsule => new CapsuleMesh(),
                PrimitiveKind.Sphere => new SphereMesh(),
                _ => new BoxMesh()
            },
            MaterialOverride = material
        };
        parent.AddChild(part);
        return part;
    }

    private static StandardMaterial3D CreateMaterial(Color color, Color emission)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = .62f,
            EmissionEnabled = emission.MaxR > .001f || emission.MaxG > .001f || emission.MaxB > .001f,
            Emission = emission,
            EmissionEnergyMultiplier = 1.2f
        };
        return material;
    }
}
