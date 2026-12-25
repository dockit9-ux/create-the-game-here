using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Gives the saved campaign ending a persistent, mobile-bounded visual echo in
/// every region. It reuses each region's authored shrine landmark, modifies only
/// the active WorldEnvironment/sun, and creates one small unshadowed effect set.
/// This is an authored atmosphere layer, not a claim of final baked-light approval.
/// </summary>
public sealed record CampaignEndingWorldProfile(
    string EndingId,
    string RegionId,
    Color Accent,
    Color Ambient,
    Color Fog,
    float FogDensityMultiplier,
    float SunEnergy,
    Vector3 ShrineAnchor,
    int ParticleCount);

public static class CampaignEndingWorldPresentation
{
    private const string PresentationNodeName = "CampaignEndingPresentation";

    public static CampaignEndingWorldProfile? ResolveProfile(
        RegionDefinition region,
        string endingId)
    {
        if (region is null || string.IsNullOrWhiteSpace(endingId) ||
            !CampaignEndingCatalog.All.Any(item => item.Id == endingId))
            return null;

        MapLocationDefinition? shrine = GameCatalog.MapLocations.FirstOrDefault(location =>
            location.RegionId == region.Id && location.Kind == MapLocationKind.Shrine);
        if (shrine is null || !shrine.MarkerPosition.IsFinite())
            return null;

        Color endingAccent = endingId switch
        {
            "ending.seal_restored" => new Color(1f, .72f, .27f, 1f),
            "ending.names_freed" => new Color(.24f, .83f, 1f, 1f),
            "ending.rift_bound" => new Color(.73f, .28f, 1f, 1f),
            _ => Colors.White
        };
        Color regionalAccent = region.Kind switch
        {
            RegionKind.EnchantedForest => new Color(.15f, .72f, .52f, 1f),
            RegionKind.VolcanicWastes => new Color(1f, .34f, .12f, 1f),
            RegionKind.FrozenHighlands => new Color(.43f, .72f, 1f, 1f),
            RegionKind.CursedSwamp => new Color(.27f, .69f, .43f, 1f),
            RegionKind.RiftCitadel => new Color(.48f, .24f, .77f, 1f),
            _ => Colors.White
        };
        Color accent = endingAccent.Lerp(regionalAccent, .18f);
        Color ambient = region.AmbientColor.Lerp(accent, .19f);
        Color fog = region.FogColor.Lerp(accent, .34f);
        float fogMultiplier = endingId switch
        {
            "ending.seal_restored" => .84f,
            "ending.names_freed" => .91f,
            "ending.rift_bound" => 1.16f,
            _ => 1f
        };
        float sunEnergy = endingId switch
        {
            "ending.seal_restored" => 1.12f,
            "ending.names_freed" => 1.02f,
            "ending.rift_bound" => .91f,
            _ => 1f
        };

        return new CampaignEndingWorldProfile(
            endingId,
            region.Id,
            accent,
            ambient,
            fog,
            fogMultiplier,
            sunEnergy,
            shrine.MarkerPosition + Vector3.Up * .18f,
            ParticleCount: 24);
    }

    public static bool TryApply(
        Node3D regionRoot,
        RegionDefinition region,
        Godot.Environment environment,
        DirectionalLight3D sun)
    {
        ArgumentNullException.ThrowIfNull(regionRoot);
        ArgumentNullException.ThrowIfNull(region);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(sun);

        if (!GodotObject.IsInstanceValid(regionRoot) ||
            !GodotObject.IsInstanceValid(environment) ||
            !GodotObject.IsInstanceValid(sun) ||
            WorldService.Instance is null ||
            !GodotObject.IsInstanceValid(WorldService.Instance))
            return false;

        Node3D? previousPresentation = regionRoot.GetNodeOrNull<Node3D>(PresentationNodeName);
        if (previousPresentation is not null)
        {
            regionRoot.RemoveChild(previousPresentation);
            previousPresentation.QueueFree();
        }

        // Restore the authored region palette before applying the newly saved ending.
        environment.AmbientLightColor = region.AmbientColor;
        environment.FogLightColor = region.FogColor;
        environment.FogDensity = region.FogDensity;
        sun.LightColor = Colors.White;
        sun.LightEnergy = 1.05f;

        HashSet<string> flags = WorldService.Instance.PersistentFlags
            .Where(pair => pair.Value)
            .Select(pair => pair.Key)
            .ToHashSet(StringComparer.Ordinal);
        CampaignEndingDefinition? ending = CampaignEndingCatalog.Resolve(flags);
        if (ending is null)
            return previousPresentation is not null;

        CampaignEndingWorldProfile? profile = ResolveProfile(region, ending.Id);
        if (profile is null)
            return false;

        environment.AmbientLightColor = profile.Ambient;
        environment.FogLightColor = profile.Fog;
        environment.FogDensity = Math.Clamp(
            region.FogDensity * profile.FogDensityMultiplier, .0001f, .08f);
        sun.LightColor = profile.Accent;
        sun.LightEnergy = Math.Clamp(profile.SunEnergy, .65f, 1.35f);

        var visualRoot = new Node3D
        {
            Name = PresentationNodeName,
            Position = Vector3.Zero
        };
        visualRoot.SetMeta("ending_id", profile.EndingId);
        visualRoot.SetMeta("region_id", profile.RegionId);
        regionRoot.AddChild(visualRoot);

        var emissive = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = new Color(
                profile.Accent.R, profile.Accent.G, profile.Accent.B, .58f),
            EmissionEnabled = true,
            Emission = profile.Accent,
            EmissionEnergyMultiplier = 1.6f
        };
        var outerRing = new MeshInstance3D
        {
            Name = "CampaignEndingShrineRing",
            Mesh = new TorusMesh
            {
                InnerRadius = .72f,
                OuterRadius = .84f,
                Rings = 10,
                RingSegments = 32
            },
            MaterialOverride = emissive,
            Position = profile.ShrineAnchor,
            Scale = new Vector3(1f, .16f, 1f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        visualRoot.AddChild(outerRing);

        var innerRing = new MeshInstance3D
        {
            Name = "CampaignEndingShrineInnerRing",
            Mesh = new TorusMesh
            {
                InnerRadius = .43f,
                OuterRadius = .49f,
                Rings = 8,
                RingSegments = 24
            },
            MaterialOverride = emissive,
            Position = profile.ShrineAnchor + Vector3.Up * .035f,
            Scale = new Vector3(1f, .12f, 1f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        visualRoot.AddChild(innerRing);

        var shrineLight = new OmniLight3D
        {
            Name = "CampaignEndingShrineLight",
            Position = profile.ShrineAnchor + Vector3.Up * .75f,
            LightColor = profile.Accent,
            LightEnergy = .68f,
            OmniRange = 5.5f,
            OmniAttenuation = 1.35f,
            ShadowEnabled = false
        };
        visualRoot.AddChild(shrineLight);

        var sparkMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = profile.Accent,
            EmissionEnabled = true,
            Emission = profile.Accent,
            EmissionEnergyMultiplier = 1.9f
        };
        var sparkMesh = new SphereMesh
        {
            Radius = .035f,
            Height = .07f,
            RadialSegments = 6,
            Rings = 3
        };
        var particleProcess = new ParticleProcessMaterial
        {
            Direction = Vector3.Up,
            Spread = 180f,
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = .68f,
            InitialVelocityMin = .08f,
            InitialVelocityMax = .48f,
            Gravity = new Vector3(0f, .18f, 0f),
            ScaleMin = .7f,
            ScaleMax = 1.35f,
            Color = profile.Accent
        };
        var sparks = new GpuParticles3D
        {
            Name = "CampaignEndingShrineSparks",
            Amount = profile.ParticleCount,
            Lifetime = 3.4,
            OneShot = false,
            Explosiveness = .08f,
            FixedFps = 30,
            LocalCoords = true,
            ProcessMaterial = particleProcess,
            DrawPass1 = sparkMesh,
            Emitting = true,
            Position = profile.ShrineAnchor + Vector3.Up * .18f
        };
        visualRoot.AddChild(sparks);

        return true;
    }

    public static bool ValidateProfiles(out string[] issues)
    {
        var failures = new List<string>();
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (CampaignEndingDefinition ending in CampaignEndingCatalog.All)
        {
            foreach (RegionDefinition region in GameCatalog.Regions)
            {
                string key = ending.Id + "|" + region.Id;
                if (!keys.Add(key))
                    failures.Add("duplicate campaign world profile: " + key);

                CampaignEndingWorldProfile? profile = ResolveProfile(region, ending.Id);
                if (profile is null)
                {
                    failures.Add("missing campaign world profile/shrine anchor: " + key);
                    continue;
                }

                if (profile.ParticleCount is < 16 or > 32 ||
                    !profile.ShrineAnchor.IsFinite() ||
                    !float.IsFinite(profile.FogDensityMultiplier) ||
                    profile.FogDensityMultiplier is < .75f or > 1.3f ||
                    profile.SunEnergy is < .65f or > 1.35f)
                    failures.Add("campaign world profile exceeds mobile bounds: " + key);
            }
        }

        issues = failures.Distinct(StringComparer.Ordinal).ToArray();
        return issues.Length == 0 && keys.Count == CampaignEndingCatalog.Count * GameCatalog.Regions.Count;
    }
}
