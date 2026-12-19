using Godot;

namespace EchoesOfTheRift.World;

/// <summary>
/// Short, mobile-budgeted world-event presentation: expanding emissive sigils,
/// one-shot GPU sparks, a fading energy column and one unshadowed light.
/// It creates no collision, navigation or persistent scene objects.
/// </summary>
public static class RegionalActivityPresentation
{
    public const double StartLifetimeSeconds = .96;
    public const double CompletionLifetimeSeconds = 1.28;

    public static bool Spawn(
        Node? parent,
        Vector3 worldPosition,
        Color themeColor,
        bool completed,
        string title)
    {
        if (parent is null || !GodotObject.IsInstanceValid(parent) ||
            !parent.IsInsideTree() || !worldPosition.IsFinite())
            return false;

        Color primary = themeColor;
        Color secondary = completed
            ? new Color(1f, .82f, .30f, 1f)
            : new Color(.38f, .92f, 1f, 1f);
        double lifetime = completed ? CompletionLifetimeSeconds : StartLifetimeSeconds;

        var root = new Node3D
        {
            Name = completed ? "RegionalActivityCompleteCinematic" : "RegionalActivityStartCinematic"
        };
        parent.AddChild(root);
        root.GlobalPosition = worldPosition + Vector3.Up * .035f;

        StandardMaterial3D primaryMaterial = Emissive(primary, completed ? 3.5f : 2.7f, .88f);
        StandardMaterial3D secondaryMaterial = Emissive(secondary, completed ? 3.2f : 2.2f, .72f);
        StandardMaterial3D columnMaterial = Emissive(primary, completed ? 2.4f : 1.8f, .32f);

        var outerMesh = new TorusMesh
        {
            InnerRadius = .76f,
            OuterRadius = 1f,
            Rings = 12,
            RingSegments = 40
        };
        outerMesh.SurfaceSetMaterial(0, primaryMaterial);
        var innerMesh = new TorusMesh
        {
            InnerRadius = .67f,
            OuterRadius = 1f,
            Rings = 10,
            RingSegments = 32
        };
        innerMesh.SurfaceSetMaterial(0, secondaryMaterial);

        var outerRing = new MeshInstance3D
        {
            Name = "ActivityOuterSigil",
            Mesh = outerMesh,
            MaterialOverride = primaryMaterial,
            Position = new Vector3(0f, .075f, 0f),
            Scale = new Vector3(.10f, .10f, .10f)
        };
        root.AddChild(outerRing);

        var innerRing = new MeshInstance3D
        {
            Name = "ActivityInnerSigil",
            Mesh = innerMesh,
            MaterialOverride = secondaryMaterial,
            Position = new Vector3(0f, .11f, 0f),
            Rotation = new Vector3(0f, .55f, 0f),
            Scale = new Vector3(.08f, .08f, .08f)
        };
        root.AddChild(innerRing);

        var columnMesh = new CylinderMesh
        {
            TopRadius = .055f,
            BottomRadius = completed ? .55f : .42f,
            Height = completed ? 4.7f : 3.6f,
            RadialSegments = 18
        };
        columnMesh.SurfaceSetMaterial(0, columnMaterial);
        var column = new MeshInstance3D
        {
            Name = "ActivityRiftColumn",
            Mesh = columnMesh,
            MaterialOverride = columnMaterial,
            Position = new Vector3(0f, completed ? 2.25f : 1.70f, 0f),
            Scale = new Vector3(1f, .012f, 1f)
        };
        root.AddChild(column);

        var sparkMaterial = Emissive(secondary, completed ? 3.8f : 2.8f, .5f);
        var sparkMesh = new SphereMesh
        {
            Radius = .04f,
            Height = .08f,
            RadialSegments = 6,
            Rings = 3
        };
        sparkMesh.SurfaceSetMaterial(0, sparkMaterial);
        var particleProcess = new ParticleProcessMaterial
        {
            Direction = Vector3.Up,
            Spread = 180f,
            InitialVelocityMin = completed ? 3.2f : 2.2f,
            InitialVelocityMax = completed ? 6.8f : 4.8f,
            Gravity = new Vector3(0f, -4.2f, 0f),
            ScaleMin = .42f,
            ScaleMax = 1.15f
        };
        var sparks = new GpuParticles3D
        {
            Name = "ActivityRiftSparks",
            Amount = completed ? 30 : 18,
            Lifetime = completed ? 1.02 : .72,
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
            Name = "ActivityPresentationLight",
            LightColor = primary,
            LightEnergy = completed ? 3.1f : 2.3f,
            OmniRange = completed ? 10f : 7.8f,
            ShadowEnabled = false
        };
        root.AddChild(light);

        var titleLabel = new Label3D
        {
            Name = "ActivityCinematicTitle",
            Text = title ?? "",
            FontSize = 38,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Shaded = false,
            DoubleSided = true,
            PixelSize = .008f,
            OutlineSize = 8,
            OutlineModulate = new Color(.012f, .018f, .04f, .95f),
            Modulate = Colors.White
        };
        titleLabel.Position = new Vector3(0f, completed ? 3.5f : 2.8f, 0f);
        root.AddChild(titleLabel);

        float outerScale = completed ? 5.0f : 3.8f;
        float innerScale = completed ? 3.65f : 2.85f;
        double ringDuration = completed ? .98 : .72;
        Tween timeline = root.CreateTween();
        timeline.SetParallel(true);
        timeline.TweenProperty(outerRing, new NodePath("scale"),
            new Vector3(outerScale, 1f, outerScale), ringDuration)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        timeline.TweenProperty(innerRing, new NodePath("scale"),
            new Vector3(innerScale, 1f, innerScale), ringDuration * .86)
            .SetTrans(Tween.TransitionType.Expo)
            .SetEase(Tween.EaseType.Out);
        timeline.TweenProperty(primaryMaterial, new NodePath("albedo_color"),
            WithAlpha(primary, 0f), ringDuration);
        timeline.TweenProperty(secondaryMaterial, new NodePath("albedo_color"),
            WithAlpha(secondary, 0f), ringDuration * .86);
        timeline.TweenProperty(column, new NodePath("scale"),
            new Vector3(1f, 1f, 1f), .36)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
        timeline.TweenProperty(columnMaterial, new NodePath("albedo_color"),
            WithAlpha(primary, 0f), lifetime * .78);
        timeline.TweenProperty(light, new NodePath("light_energy"), 0f, .72);
        timeline.TweenProperty(titleLabel, new NodePath("position"),
            titleLabel.Position + Vector3.Up * .72f, lifetime);
        timeline.Chain();
        timeline.TweenInterval(Math.Max(.02, lifetime - ringDuration));
        timeline.TweenCallback(Callable.From(root.QueueFree));
        return true;
    }

    private static StandardMaterial3D Emissive(Color color, float energy, float roughness) =>
        new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = color,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = new Color(color.R, color.G, color.B),
            EmissionEnergyMultiplier = energy,
            Roughness = roughness,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

    private static Color WithAlpha(Color color, float alpha) =>
        new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0f, 1f));
}
