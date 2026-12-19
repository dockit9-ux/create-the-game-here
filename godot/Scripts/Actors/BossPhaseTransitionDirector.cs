using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Bounded mobile boss phase-transition presentation.
/// Uses two expanding emissive ground rings, a short energy column,
/// one unshadowed OmniLight3D and a small one-shot GPU spark burst.
/// No collision, navigation, or persistent gameplay state is created.
/// </summary>
public static class BossPhaseTransitionDirector
{
    public const double PhaseTwoLifetimeSeconds = 1.02;
    public const double PhaseThreeLifetimeSeconds = 1.22;

    public static Color ResolvePrimaryColor(int phaseNumber) => phaseNumber switch
    {
        2 => new Color(1f, .30f, .075f, 1f),
        3 => new Color(.72f, .22f, 1f, 1f),
        _ => Colors.White
    };

    public static Color ResolveSecondaryColor(int phaseNumber) => phaseNumber switch
    {
        2 => new Color(1f, .78f, .22f, 1f),
        3 => new Color(.18f, .82f, 1f, 1f),
        _ => Colors.White
    };

    public static int ResolveParticleCount(int phaseNumber) => phaseNumber switch
    {
        2 => 24,
        3 => 36,
        _ => 0
    };

    public static double ResolveLifetime(int phaseNumber) => phaseNumber switch
    {
        2 => PhaseTwoLifetimeSeconds,
        3 => PhaseThreeLifetimeSeconds,
        _ => 0
    };

    public static bool Spawn(Node? parent, Vector3 worldPosition, int phaseNumber)
    {
        if (phaseNumber is not (2 or 3) ||
            parent is null || !GodotObject.IsInstanceValid(parent) ||
            !parent.IsInsideTree() || !worldPosition.IsFinite())
            return false;

        Color primary = ResolvePrimaryColor(phaseNumber);
        Color secondary = ResolveSecondaryColor(phaseNumber);
        bool finalPhase = phaseNumber == 3;
        double lifetime = ResolveLifetime(phaseNumber);

        var root = new Node3D
        {
            Name = finalPhase ? "BossFinalPhaseTransition" : "BossSecondPhaseTransition"
        };
        parent.AddChild(root);
        root.GlobalPosition = worldPosition + Vector3.Up * .045f;

        var primaryMaterial = CreateEmissiveMaterial(primary, finalPhase ? 3.6f : 2.7f, .88f);
        var secondaryMaterial = CreateEmissiveMaterial(secondary, finalPhase ? 3.1f : 2.2f, .72f);
        var columnMaterial = CreateEmissiveMaterial(primary, finalPhase ? 2.3f : 1.7f, .34f);

        var primaryRingMesh = new TorusMesh
        {
            InnerRadius = .76f,
            OuterRadius = 1f,
            Rings = 12,
            RingSegments = 40
        };
        var secondaryRingMesh = new TorusMesh
        {
            InnerRadius = .68f,
            OuterRadius = 1f,
            Rings = 10,
            RingSegments = 32
        };
        primaryRingMesh.SurfaceSetMaterial(0, primaryMaterial);
        secondaryRingMesh.SurfaceSetMaterial(0, secondaryMaterial);

        var primaryRing = new MeshInstance3D
        {
            Name = "PhaseWavePrimaryRing",
            Mesh = primaryRingMesh,
            MaterialOverride = primaryMaterial,
            Position = new Vector3(0f, .075f, 0f),
            Scale = new Vector3(.12f, .12f, .12f)
        };
        root.AddChild(primaryRing);

        var secondaryRing = new MeshInstance3D
        {
            Name = "PhaseWaveSecondaryRing",
            Mesh = secondaryRingMesh,
            MaterialOverride = secondaryMaterial,
            Position = new Vector3(0f, .11f, 0f),
            Rotation = new Vector3(0f, .48f, 0f),
            Scale = new Vector3(.08f, .08f, .08f)
        };
        root.AddChild(secondaryRing);

        var columnMesh = new CylinderMesh
        {
            TopRadius = finalPhase ? .075f : .095f,
            BottomRadius = finalPhase ? .62f : .48f,
            Height = finalPhase ? 5.2f : 4.1f,
            RadialSegments = 20
        };
        columnMesh.SurfaceSetMaterial(0, columnMaterial);
        var column = new MeshInstance3D
        {
            Name = "PhaseEnergyColumn",
            Mesh = columnMesh,
            MaterialOverride = columnMaterial,
            Position = new Vector3(0f, finalPhase ? 2.48f : 1.96f, 0f),
            Scale = new Vector3(1f, .015f, 1f)
        };
        root.AddChild(column);

        var sparkMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = secondary,
            EmissionEnabled = true,
            Emission = secondary,
            EmissionEnergyMultiplier = finalPhase ? 3.4f : 2.5f
        };
        var sparkMesh = new SphereMesh
        {
            Radius = .042f,
            Height = .084f,
            RadialSegments = 6,
            Rings = 3
        };
        sparkMesh.SurfaceSetMaterial(0, sparkMaterial);
        var particleProcess = new ParticleProcessMaterial
        {
            Direction = Vector3.Up,
            Spread = 180f,
            InitialVelocityMin = finalPhase ? 3.0f : 2.2f,
            InitialVelocityMax = finalPhase ? 6.6f : 4.8f,
            Gravity = new Vector3(0f, -4.2f, 0f),
            ScaleMin = .42f,
            ScaleMax = 1.15f
        };
        var sparks = new GpuParticles3D
        {
            Name = "PhaseRiftSparkBurst",
            Amount = ResolveParticleCount(phaseNumber),
            Lifetime = finalPhase ? .92 : .78,
            OneShot = true,
            Explosiveness = .96f,
            LocalCoords = false,
            ProcessMaterial = particleProcess,
            DrawPass1 = sparkMesh,
            Emitting = false
        };
        root.AddChild(sparks);
        sparks.Emitting = true;

        var light = new OmniLight3D
        {
            Name = "PhaseTransitionLight",
            LightColor = primary,
            LightEnergy = finalPhase ? 3.4f : 2.65f,
            OmniRange = finalPhase ? 11f : 8.5f,
            ShadowEnabled = false
        };
        root.AddChild(light);

        float primaryScale = finalPhase ? 5.25f : 4.15f;
        float secondaryScale = finalPhase ? 3.8f : 3.05f;
        double ringDuration = finalPhase ? .94 : .78;
        double columnDuration = finalPhase ? .48 : .38;

        Tween timeline = root.CreateTween();
        timeline.SetParallel(true);
        timeline.TweenProperty(primaryRing, new NodePath("scale"),
            new Vector3(primaryScale, 1f, primaryScale), ringDuration)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        timeline.TweenProperty(secondaryRing, new NodePath("scale"),
            new Vector3(secondaryScale, 1f, secondaryScale), ringDuration * .84)
            .SetTrans(Tween.TransitionType.Expo)
            .SetEase(Tween.EaseType.Out);
        timeline.TweenProperty(primaryMaterial, new NodePath("albedo_color"),
            WithAlpha(primary, 0f), ringDuration);
        timeline.TweenProperty(secondaryMaterial, new NodePath("albedo_color"),
            WithAlpha(secondary, 0f), ringDuration * .84);
        timeline.TweenProperty(column, new NodePath("scale"),
            new Vector3(1f, 1f, 1f), columnDuration)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
        timeline.TweenProperty(columnMaterial, new NodePath("albedo_color"),
            WithAlpha(primary, 0f), lifetime * .72);
        timeline.TweenProperty(light, new NodePath("light_energy"), 0f, .72);
        timeline.Chain();
        timeline.TweenInterval(Math.Max(.02, lifetime - ringDuration));
        timeline.TweenCallback(Callable.From(root.QueueFree));
        return true;
    }

    private static StandardMaterial3D CreateEmissiveMaterial(
        Color color, float emissionEnergy, float roughness) =>
        new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = color,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = new Color(color.R, color.G, color.B),
            EmissionEnergyMultiplier = emissionEnergy,
            Roughness = roughness,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

    private static Color WithAlpha(Color color, float alpha) =>
        new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0f, 1f));
}
