using Godot;
using EchoesOfTheRift.Actors;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Short-lived, Android-budgeted combat impact feedback.
/// Immutable meshes, materials and particle process resources are cached by weapon
/// style. Each hit allocates only its short-lived scene nodes and tween state.
/// No lights, shadows, physics bodies or per-hit material duplication are created.
/// </summary>
public static class CombatImpactFeedback
{
    private const float EffectLifetimeSeconds = .28f;
    private static readonly Dictionary<string, ImpactResources> ResourceCache =
        new(StringComparer.OrdinalIgnoreCase);

    private sealed class ImpactResources
    {
        public required SphereMesh FlashMesh { get; init; }
        public required StandardMaterial3D FlashMaterial { get; init; }
        public required TorusMesh RingMesh { get; init; }
        public required StandardMaterial3D RingMaterial { get; init; }
        public required SphereMesh SparkMesh { get; init; }
        public required ParticleProcessMaterial ParticleProcess { get; init; }
        public required int SparkCount { get; init; }
    }

    public static Color ResolveImpactColor(
        string weaponStyle, bool critical, string formId = "")
    {
        Color weaponColor = critical
            ? new Color(1f, .72f, .20f, 1f)
            : (weaponStyle ?? "").Trim().ToLowerInvariant() switch
            {
                "dual_blades" => new Color(.35f, .86f, 1f, 1f),
                "greatsword" => new Color(1f, .48f, .18f, 1f),
                "spear" => new Color(.72f, .88f, 1f, 1f),
                "bow" => new Color(.34f, 1f, .62f, 1f),
                "energy_weapon" => new Color(.74f, .38f, 1f, 1f),
                _ => new Color(.48f, .88f, 1f, 1f)
            };

        if (string.IsNullOrWhiteSpace(formId))
            return weaponColor;

        HeroPresentationProfile identity = HeroPresentationProfiles.Get(formId);
        return critical
            ? weaponColor.Lerp(identity.PrimaryAccent, .28f)
            : HeroPresentationProfiles.ResolveWeaponTrailColor(identity.FormId, weaponStyle);
    }

    private static string ResolveCacheKey(
        string weaponStyle, bool critical, string formId)
    {
        string formKey = string.IsNullOrWhiteSpace(formId)
            ? "neutral"
            : HeroPresentationProfiles.ResolveFormId(formId);
        string styleKey = string.IsNullOrWhiteSpace(weaponStyle)
            ? "single_sword"
            : weaponStyle.Trim().ToLowerInvariant();
        return formKey + "|" + (critical ? "critical" : "normal") + "|" + styleKey;
    }

    private static ImpactResources GetResources(
        string weaponStyle, bool critical, string formId)
    {
        string key = ResolveCacheKey(weaponStyle, critical, formId);
        if (ResourceCache.TryGetValue(key, out ImpactResources? cached))
            return cached;

        Color color = ResolveImpactColor(weaponStyle, critical, formId);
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

        var resources = new ImpactResources
        {
            FlashMesh = flashMesh,
            FlashMaterial = flashMaterial,
            RingMesh = ringMesh,
            RingMaterial = ringMaterial,
            SparkMesh = sparkMesh,
            ParticleProcess = process,
            SparkCount = critical ? 12 : 8
        };
        ResourceCache.Add(key, resources);
        return resources;
    }

    public static bool Spawn(
        Node? parent,
        Vector3 worldPosition,
        Vector3 direction,
        string weaponStyle,
        bool critical = false,
        string formId = "")
    {
        if (parent is null || !GodotObject.IsInstanceValid(parent) ||
            !worldPosition.IsFinite() || !direction.IsFinite())
            return false;

        ImpactResources resources = GetResources(weaponStyle, critical, formId);
        var root = new Node3D { Name = "CombatImpactFeedback" };
        parent.AddChild(root);
        root.GlobalPosition = worldPosition;
        if (!string.IsNullOrWhiteSpace(formId))
            root.SetMeta("eotr_impact_form_id", HeroPresentationProfiles.ResolveFormId(formId));
        if (direction.LengthSquared() > .001f)
            root.LookAt(worldPosition + direction.Normalized(), Vector3.Up);

        var flash = new MeshInstance3D
        {
            Name = "ImpactFlash",
            Mesh = resources.FlashMesh,
            MaterialOverride = resources.FlashMaterial,
            Scale = Vector3.One * .25f
        };
        root.AddChild(flash);

        var ring = new MeshInstance3D
        {
            Name = "ImpactEnergyRing",
            Mesh = resources.RingMesh,
            MaterialOverride = resources.RingMaterial,
            Scale = Vector3.One * .22f
        };
        root.AddChild(ring);

        var sparks = new GpuParticles3D
        {
            Name = "ImpactSparks",
            Amount = resources.SparkCount,
            Lifetime = .24,
            OneShot = true,
            Explosiveness = .98f,
            LocalCoords = false,
            ProcessMaterial = resources.ParticleProcess,
            DrawPass1 = resources.SparkMesh,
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
        tween.TweenProperty(flash, new NodePath("transparency"), 1f, .19);
        tween.TweenProperty(ring, new NodePath("transparency"), 1f, .22);
        tween.Chain();
        tween.TweenInterval(Math.Max(0.01, EffectLifetimeSeconds - .22));
        tween.TweenCallback(Callable.From(root.QueueFree));
        return true;
    }

    public static float ResolveFlashScale(bool critical) => critical ? 1.65f : 1.25f;
    public static int ResolveSparkCount(bool critical) => critical ? 12 : 8;
    public static int CachedStyleResourceSetCount => ResourceCache.Count;
}
