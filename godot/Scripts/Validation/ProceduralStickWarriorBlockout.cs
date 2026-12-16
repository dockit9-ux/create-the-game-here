using Godot;

namespace EchoesOfTheRift.Validation;

/// <summary>
/// Faithful Godot C# port of Unity ProceduralStickWarrior.
/// Temporary articulated blockout rig for validation only, not final skinned art.
/// Disabled by default and intentionally absent from production world scenes.
/// </summary>
public partial class ProceduralStickWarriorBlockout : Node3D
{
    private enum PrimitiveKind { Capsule, Sphere, Box, Cylinder }

    [Export] public bool Enabled { get; set; }
    [Export] public NodePath MotorPath { get; set; } = new();
    [Export(PropertyHint.Range, "0,30,0.1")] public float AnimationSpeed { get; set; } = 8f;

    private CharacterBody3D? _motor;
    private Node3D? _visualRoot;
    private Node3D? _chest;
    private Node3D? _leftArm;
    private Node3D? _rightArm;
    private Node3D? _leftForearm;
    private Node3D? _rightForearm;
    private Node3D? _leftLeg;
    private Node3D? _rightLeg;
    private StandardMaterial3D? _bodyMaterial;
    private StandardMaterial3D? _armorMaterial;
    private StandardMaterial3D? _accentMaterial;
    private StandardMaterial3D? _bladeMaterial;
    private float _gaitPhase;
    private float _movementBlend;

    public bool IsBuilt => _visualRoot is not null;

    public override void _Ready()
    {
        _motor = GetNodeOrNull<CharacterBody3D>(MotorPath);
        if (Enabled)
            BuildBlockout();
    }

    public void BuildBlockout()
    {
        if (!Enabled || _visualRoot is not null)
            return;

        _bodyMaterial = CreateMaterial(new Color(.075f, .09f, .13f), Colors.Black);
        _armorMaterial = CreateMaterial(new Color(.38f, .44f, .54f), Colors.Black);
        _accentMaterial = CreateMaterial(new Color(.03f, .78f, .83f), new Color(.02f, .42f, .48f));
        _bladeMaterial = CreateMaterial(new Color(.72f, .88f, .94f), new Color(.08f, .32f, .38f));

        _visualRoot = new Node3D { Name = "Procedural Warrior Blockout Rig" };
        AddChild(_visualRoot);

        Part("Hips", PrimitiveKind.Capsule, _visualRoot,
            new Vector3(0, .91f, 0), new Vector3(.24f, .17f, .16f), _bodyMaterial);
        _chest = Part("Torso", PrimitiveKind.Capsule, _visualRoot,
            new Vector3(0, 1.27f, 0), new Vector3(.25f, .30f, .17f), _bodyMaterial);
        Part("Chest Armour", PrimitiveKind.Box, _chest,
            new Vector3(0, .02f, .115f), new Vector3(.40f, .28f, .055f), _armorMaterial);
        Part("Rift Chest Sigil", PrimitiveKind.Sphere, _chest,
            new Vector3(0, .02f, .174f), new Vector3(.085f, .085f, .035f), _accentMaterial);
        Part("Neck", PrimitiveKind.Cylinder, _visualRoot,
            new Vector3(0, 1.63f, 0), new Vector3(.07f, .075f, .07f), _armorMaterial);

        Node3D head = Part("Head", PrimitiveKind.Sphere, _visualRoot,
            new Vector3(0, 1.82f, 0), new Vector3(.19f, .22f, .17f), _bodyMaterial);
        Part("Face Visor", PrimitiveKind.Box, head,
            new Vector3(0, -.01f, .145f), new Vector3(.23f, .055f, .045f), _accentMaterial);
        Part("Left Shoulder Guard", PrimitiveKind.Sphere, _visualRoot,
            new Vector3(-.29f, 1.47f, 0), new Vector3(.19f, .16f, .20f), _armorMaterial);
        Part("Right Shoulder Guard", PrimitiveKind.Sphere, _visualRoot,
            new Vector3(.29f, 1.47f, 0), new Vector3(.19f, .16f, .20f), _armorMaterial);

        _leftArm = Part("Left Upper Arm Pivot", PrimitiveKind.Sphere, _visualRoot,
            new Vector3(-.31f, 1.43f, 0), Vector3.One * .07f, _bodyMaterial);
        Part("Left Upper Arm", PrimitiveKind.Capsule, _leftArm,
            new Vector3(0, -.20f, 0), new Vector3(.095f, .19f, .095f), _bodyMaterial);
        _leftForearm = Part("Left Forearm Pivot", PrimitiveKind.Sphere, _leftArm,
            new Vector3(0, -.40f, 0), Vector3.One * .055f, _bodyMaterial);
        Part("Left Forearm Armour", PrimitiveKind.Capsule, _leftForearm,
            new Vector3(0, -.18f, 0), new Vector3(.105f, .18f, .105f), _armorMaterial);
        Part("Left Hand", PrimitiveKind.Sphere, _leftForearm,
            new Vector3(0, -.38f, .015f), new Vector3(.08f, .075f, .075f), _bodyMaterial);

        _rightArm = Part("Right Upper Arm Pivot", PrimitiveKind.Sphere, _visualRoot,
            new Vector3(.31f, 1.43f, 0), Vector3.One * .07f, _bodyMaterial);
        Part("Right Upper Arm", PrimitiveKind.Capsule, _rightArm,
            new Vector3(0, -.20f, 0), new Vector3(.095f, .19f, .095f), _bodyMaterial);
        _rightForearm = Part("Right Forearm Pivot", PrimitiveKind.Sphere, _rightArm,
            new Vector3(0, -.40f, 0), Vector3.One * .055f, _bodyMaterial);
        Part("Right Forearm Armour", PrimitiveKind.Capsule, _rightForearm,
            new Vector3(0, -.18f, 0), new Vector3(.105f, .18f, .105f), _armorMaterial);
        Node3D rightHand = Part("Right Hand", PrimitiveKind.Sphere, _rightForearm,
            new Vector3(0, -.38f, .015f), new Vector3(.08f, .075f, .075f), _bodyMaterial);
        CreateSword(rightHand);

        _leftLeg = Part("Left Thigh Pivot", PrimitiveKind.Sphere, _visualRoot,
            new Vector3(-.13f, .79f, 0), Vector3.One * .07f, _bodyMaterial);
        Part("Left Thigh", PrimitiveKind.Capsule, _leftLeg,
            new Vector3(0, -.22f, 0), new Vector3(.12f, .23f, .12f), _bodyMaterial);
        Node3D leftShin = Part("Left Knee", PrimitiveKind.Sphere, _leftLeg,
            new Vector3(0, -.43f, 0), Vector3.One * .065f, _armorMaterial);
        Part("Left Shin", PrimitiveKind.Capsule, leftShin,
            new Vector3(0, -.20f, 0), new Vector3(.105f, .21f, .105f), _armorMaterial);
        Part("Left Foot", PrimitiveKind.Box, leftShin,
            new Vector3(0, -.41f, .07f), new Vector3(.16f, .09f, .28f), _bodyMaterial);

        _rightLeg = Part("Right Thigh Pivot", PrimitiveKind.Sphere, _visualRoot,
            new Vector3(.13f, .79f, 0), Vector3.One * .07f, _bodyMaterial);
        Part("Right Thigh", PrimitiveKind.Capsule, _rightLeg,
            new Vector3(0, -.22f, 0), new Vector3(.12f, .23f, .12f), _bodyMaterial);
        Node3D rightShin = Part("Right Knee", PrimitiveKind.Sphere, _rightLeg,
            new Vector3(0, -.43f, 0), Vector3.One * .065f, _armorMaterial);
        Part("Right Shin", PrimitiveKind.Capsule, rightShin,
            new Vector3(0, -.20f, 0), new Vector3(.105f, .21f, .105f), _armorMaterial);
        Part("Right Foot", PrimitiveKind.Box, rightShin,
            new Vector3(0, -.41f, .07f), new Vector3(.16f, .09f, .28f), _bodyMaterial);

        Part("Back Rift Core", PrimitiveKind.Sphere, _visualRoot,
            new Vector3(0, 1.32f, -.18f), new Vector3(.18f, .22f, .10f), _accentMaterial);
    }

    public override void _Process(double delta)
    {
        if (_visualRoot is null || !GodotObject.IsInstanceValid(_visualRoot) || !Enabled)
            return;

        Vector3 movement = _motor?.Velocity ?? Vector3.Zero;
        _movementBlend = Mathf.MoveToward(_movementBlend,
            new Vector2(movement.X, movement.Z).LengthSquared() > .02f ? 1f : 0f,
            (float)delta * 5f);

        if (_movementBlend > .01f)
            _gaitPhase += (float)delta * AnimationSpeed;

        float swing = Mathf.Sin(_gaitPhase) * 28f * _movementBlend;
        float reverse = Mathf.Sin(_gaitPhase + Mathf.Pi) * 28f * _movementBlend;

        if (_leftLeg is not null) _leftLeg.RotationDegrees = new Vector3(swing, 0, 0);
        if (_rightLeg is not null) _rightLeg.RotationDegrees = new Vector3(reverse, 0, 0);
        if (_leftArm is not null) _leftArm.RotationDegrees = new Vector3(reverse * .8f - 6f, 0, 0);
        if (_rightArm is not null) _rightArm.RotationDegrees = new Vector3(swing * .8f - 6f, 0, 0);
        if (_leftForearm is not null) _leftForearm.RotationDegrees = new Vector3(-12f - _movementBlend * 12f, 0, 0);
        if (_rightForearm is not null) _rightForearm.RotationDegrees = new Vector3(-12f - _movementBlend * 12f, 0, 0);

        if (_chest is not null)
            _chest.Scale = new Vector3(_chest.Scale.X,
                .30f + Mathf.Sin((float)Time.GetTicksMsec() / 1000f * 2.2f) * .006f,
                _chest.Scale.Z);
    }

    private void CreateSword(Node3D hand)
    {
        Node3D grip = Part("Sword Grip", PrimitiveKind.Cylinder, hand,
            new Vector3(0, -.04f, .02f), new Vector3(.025f, .13f, .025f),
            _bodyMaterial!, new Vector3(90, 0, 0));
        Part("Sword Guard", PrimitiveKind.Box, grip,
            new Vector3(0, .10f, 0), new Vector3(.24f, .045f, .05f), _accentMaterial!);
        Part("Sword Blade", PrimitiveKind.Box, grip,
            new Vector3(0, .40f, 0), new Vector3(.11f, .58f, .035f), _bladeMaterial!);
    }

    private static Node3D Part(string partName, PrimitiveKind primitive, Node3D parent,
        Vector3 localPosition, Vector3 localScale, StandardMaterial3D material,
        Vector3 localRotationDegrees = default)
    {
        var part = new MeshInstance3D
        {
            Name = partName,
            Position = localPosition,
            Scale = localScale,
            RotationDegrees = localRotationDegrees,
            Mesh = primitive switch
            {
                PrimitiveKind.Capsule => new CapsuleMesh(),
                PrimitiveKind.Sphere => new SphereMesh(),
                PrimitiveKind.Box => new BoxMesh(),
                _ => new CylinderMesh()
            },
            MaterialOverride = material
        };
        parent.AddChild(part);
        return part;
    }

    private static StandardMaterial3D CreateMaterial(Color baseColor, Color emission)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = baseColor,
            Roughness = .62f,
            EmissionEnabled = emission.MaxR > .001f || emission.MaxG > .001f || emission.MaxB > .001f,
            Emission = emission,
            EmissionEnergyMultiplier = 1.2f
        };
    }
}
