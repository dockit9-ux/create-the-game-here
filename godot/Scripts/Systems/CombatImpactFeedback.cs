using Godot;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Short-lived, Android-budgeted combat impact feedback.
/// Uses one small unshaded flash, one thin energy ring and eight GPU sparks.
/// It creates no lights, shadows, collision bodies or persistent world nodes.
/// </summary>
public static class CombatImpactFeedback
{
    private const float EffectLifetimeSeconds = .28f;

    public static Color ResolveImpactColor(string weaponStyle, bool critical)
    {
        if (critical)
            return new Color(1f, .72f, .20f, 1f);

        return (weaponStyle ?? "").Trim().ToLowerInvariant() switch
        {
            "dual_blades" => new Color(.35f, .86f, 1f, 1f),
            "greatsword" => new Color(1f, .48f, .18f, 1f),
            "spear" => new Color(.72f, .88f, 1f, 1f),
            "bow" => new Color(.34f, 1f, .62f, 1f),
            "energy_weapon" => new Color(.74f, .38f, 1f, 1f),
            _ => new Color(.48f, .88f, 1f, 1f)
        };
    }

    public static bool Spawn(
        Node? parent,
        Vector3 worldPosition,
        Vector3 direction,
        string weaponStyle,
        bool critical = false)
    {
        if (parent is null || !GodotObject.IsInstanceValid(parent) ||
            !worldPosition.IsFinite() || !direction.IsFinite())
            return false;

        Color color = ResolveImpactColor(weaponStyle, critical);
        var root = new Node3D { Name = "CombatImpactFeedback" };
        parent.AddChild(root);
        root.GlobalPosition = worldPosition;
        if (direction.LengthSquared() > .001f)
            root.LookAt(worldPosition + direction.Normalized(), Vector3.Up);

        var flashMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = critical ? 2.8f : 1.8f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        var flashMesh = new SphereMesh
        {
            Radius = critical ? .105f : .075f,
            Height = critical ? .21f : .15f,
            RadialSegments = 12,
            Rings = 6
        };
        flashMesh.SurfaceSetMaterial(0, flashMaterial);
        var flash = new MeshInstance3D
        {
            Name = "ImpactFlash",
            Mesh = flashMesh,
            Scale = Vector3.One * .25f
        };
        root.AddChild(flash);

        var ringMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(color.R, color.G, color.B, .88f),
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = critical ? 2.2f : 1.35f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        var ringMesh = new TorusMesh
        {
            InnerRadius = critical ? .045f : .032f,
            OuterRadius = critical ? .25f : .19f,
            Rings = 8,
            RingSegments = 16
        };
        ringMesh.SurfaceSetMaterial(0, ringMaterial);
        var ring = new MeshInstance3D
        {
            Name = "ImpactEnergyRing",
            Mesh = ringMesh,
            Scale = Vector3.One * .22f
        };
        root.AddChild(ring);

        var sparkMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = critical ? 3f : 2f
        };
        var sparkMesh = new SphereMesh
        {
            Radius = .035f,
            Height = .07f,
            RadialSegments = 6,
            Rings = 3
        };
        sparkMesh.SurfaceSetMaterial(0, sparkMaterial);
        var process = new ParticleProcessMaterial
        {
            Direction = Vector3.Up,
            Spread = 180f,
            InitialVelocityMin = critical ? 2.2f : 1.35f,
            InitialVelocityMax = critical ? 4.8f : 3.1f,
            Gravity = new Vector3(0f, -5.5f, 0f),
            ScaleMin = .45f,
            ScaleMax = 1.1f
        };
        var sparks = new GPUParticles3D
        {
            Name = "ImpactSparks",
            Amount = critical ? 12 : 8,
            Lifetime = .24,
            OneShot = true,
            Explosiveness = .98f,
            LocalCoords = false,
            ProcessMaterial = process,
            DrawPass1 = sparkMesh,
            Emitting = false
        };
        root.AddChild(sparks);
        sparks.Emitting = true;

        Tween tween = root.CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(flash, new NodePath("scale"),
            Vector3.One * (critical ? 1.65f : 1.25f), .16);
        tween.TweenProperty(ring, new NodePath("scale"),
            Vector3.One * (critical ? 2.0f : 1.6f), .22);
        tween.TweenProperty(flashMaterial, new NodePath("albedo_color"),
            new Color(color.R, color.G, color.B, 0f), .19);
        tween.TweenProperty(ringMaterial, new NodePath("albedo_color"),
            new Color(color.R, color.G, color.B, 0f), .22);
        double remainingLifetime = Math.Max(0.01, EffectLifetimeSeconds - .22);
        tween.Chain();
        tween.TweenInterval(remainingLifetime);
        tween.TweenCallback(Callable.From(root.QueueFree));
        return true;
    }

    public static float ResolveFlashScale(bool critical) => critical ? 1.65f : 1.25f;
    public static int ResolveSparkCount(bool critical) => critical ? 12 : 8;
}
