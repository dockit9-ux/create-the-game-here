using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Applies region-specific, authored Blender PBR texture sets to imported
/// environment material surfaces. Static terrain/stone/wood/metal/crystal use
/// world-space triplanar mapping; foliage and water receive dedicated mobile
/// shaders. The source FBX meshes and material slots are preserved.
/// </summary>
public static class MobilePbrMaterialFactory
{
    private static readonly string[] RegionIds =
    [
        "verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"
    ];

    private static readonly string[] PbrCategories =
    [
        "terrain", "stone", "wood", "metal", "crystal", "foliage"
    ];

    private static readonly string[] PbrMaps =
    [
        "albedo", "normal", "detail_normal", "orm"
    ];

    private static readonly string PbrShaderPath =
        "res://Shaders/Mobile/triplanar_pbr_orm.gdshader";
    private static readonly string FoliageShaderPath =
        "res://Shaders/Mobile/foliage_wind.gdshader";
    private static readonly string WaterShaderPath =
        "res://Shaders/Mobile/water_surface.gdshader";

    public sealed record ApplicationSummary(
        int MeshInstances,
        int Surfaces,
        int AppliedSurfaces,
        int TerrainSurfaces,
        int StoneSurfaces,
        int WoodSurfaces,
        int MetalSurfaces,
        int CrystalSurfaces,
        int FoliageSurfaces,
        int WaterSurfaces,
        int ExcludedCollisionMeshes,
        string[] UnassignedSurfaceDetails)
    {
        public int UnassignedSurfaces => UnassignedSurfaceDetails?.Length ?? Math.Max(0, Surfaces - AppliedSurfaces);
    }

    public static string TexturePath(string regionId, string category, string map) =>
        $"res://art/regions/materials/{GameCatalog.NormalizeRegionId(regionId)}/{category}_{map}.png";

    public static bool HasCompleteTextureLibrary(string regionId)
    {
        string normalized = GameCatalog.NormalizeRegionId(regionId);
        if (!RegionIds.Contains(normalized, StringComparer.Ordinal))
            return false;

        foreach (string category in PbrCategories)
        foreach (string map in PbrMaps)
        {
            string path = TexturePath(normalized, category, map);
            if (!ResourceLoader.Exists(path))
                return false;
        }

        return ResourceLoader.Exists(PbrShaderPath) &&
            ResourceLoader.Exists(FoliageShaderPath) &&
            ResourceLoader.Exists(WaterShaderPath);
    }

    public static bool ValidateAllTextureLibraries(out string failure)
    {
        foreach (string regionId in RegionIds)
        {
            if (!HasCompleteTextureLibrary(regionId))
            {
                failure = $"The original PBR texture set is incomplete for '{regionId}'.";
                return false;
            }
        }

        failure = "";
        return true;
    }

    public static bool TryResolveMaterialCategory(
        string regionId, string materialName, out string category)
    {
        string region = GameCatalog.NormalizeRegionId(regionId);
        string name = (materialName ?? "").ToLowerInvariant();

        if (!RegionIds.Contains(region, StringComparer.Ordinal) ||
            string.IsNullOrWhiteSpace(name) ||
            (!name.Contains("eotr", StringComparison.Ordinal) &&
             !name.Contains(region.Replace('_', ' '), StringComparison.Ordinal)))
        {
            category = "";
            return false;
        }

        if (name.Contains("water", StringComparison.Ordinal) ||
            name.Contains("river", StringComparison.Ordinal) ||
            name.Contains("pool", StringComparison.Ordinal) ||
            name.Contains("enamel", StringComparison.Ordinal) ||
            name.Contains("lava", StringComparison.Ordinal) ||
            (region == "ember_scar" && name.Contains("energy", StringComparison.Ordinal)))
        {
            category = "water";
            return true;
        }

        if (name.Contains("foliage", StringComparison.Ordinal) ||
            name.Contains("canopy", StringComparison.Ordinal) ||
            name.Contains("fern", StringComparison.Ordinal) ||
            name.Contains("reed", StringComparison.Ordinal) ||
            name.Contains("moss", StringComparison.Ordinal) ||
            name.Contains("grass", StringComparison.Ordinal) ||
            name.Contains("bough", StringComparison.Ordinal) ||
            name.Contains("pine", StringComparison.Ordinal) ||
            name.Contains("mushroom", StringComparison.Ordinal) ||
            name.Contains("mooncap", StringComparison.Ordinal))
        {
            category = "foliage";
            return true;
        }

        if (name.Contains("sand", StringComparison.Ordinal))
        {
            category = "terrain";
            return true;
        }

        if (name.Contains("terrain", StringComparison.Ordinal) ||
            name.Contains("ground", StringComparison.Ordinal))
        {
            category = "terrain";
            return true;
        }

        if (name.Contains("bark", StringComparison.Ordinal) ||
            name.Contains("wood", StringComparison.Ordinal) ||
            name.Contains("root", StringComparison.Ordinal) ||
            name.Contains("trunk", StringComparison.Ordinal) ||
            name.Contains("stilt", StringComparison.Ordinal) ||
            name.Contains("hut", StringComparison.Ordinal) ||
            name.Contains("log", StringComparison.Ordinal))
        {
            category = "wood";
            return true;
        }

        if (name.Contains("metal", StringComparison.Ordinal) ||
            name.Contains("bronze", StringComparison.Ordinal) ||
            name.Contains("iron", StringComparison.Ordinal) ||
            name.Contains("gold", StringComparison.Ordinal))
        {
            category = "metal";
            return true;
        }

        if (name.Contains("crystal", StringComparison.Ordinal) ||
            name.Contains("energy", StringComparison.Ordinal) ||
            name.Contains("rune", StringComparison.Ordinal) ||
            name.Contains("rift", StringComparison.Ordinal) ||
            name.Contains("accent", StringComparison.Ordinal) ||
            name.Contains("glow", StringComparison.Ordinal))
        {
            category = "crystal";
            return true;
        }

        category = "stone";
        return true;
    }

    public static ApplicationSummary ApplyToRegion(string regionId, Node3D artRoot)
    {
        if (artRoot is null || !GodotObject.IsInstanceValid(artRoot))
            throw new ArgumentException("A valid authored region art root is required.", nameof(artRoot));

        string normalized = GameCatalog.NormalizeRegionId(regionId);
        if (!HasCompleteTextureLibrary(normalized))
            throw new InvalidOperationException(
                $"The original mobile PBR texture library is incomplete for '{normalized}'.");

        Shader? pbrShader = GD.Load<Shader>(PbrShaderPath);
        Shader? foliageShader = GD.Load<Shader>(FoliageShaderPath);
        Shader? waterShader = GD.Load<Shader>(WaterShaderPath);
        if (pbrShader is null || foliageShader is null || waterShader is null)
            throw new InvalidOperationException("One or more required Android Mobile material shaders failed to load.");

        var materials = new Dictionary<string, ShaderMaterial>(StringComparer.Ordinal);
        int meshes = 0;
        int surfaces = 0;
        int applied = 0;
        int terrainCount = 0;
        int stoneCount = 0;
        int woodCount = 0;
        int metalCount = 0;
        int crystalCount = 0;
        int foliageCount = 0;
        int waterCount = 0;
        int excludedCollisionMeshes = 0;
        var unassignedSurfaceDetails = new List<string>();

        foreach (MeshInstance3D meshInstance in FindDescendants<MeshInstance3D>(artRoot))
        {
            // The terrain collider is a physics-only duplicate. It is never part
            // of the visible PBR material pass and must not count as an unassigned
            // render surface.
            if (meshInstance.Name.ToString().Contains("TerrainCollision", StringComparison.OrdinalIgnoreCase))
            {
                excludedCollisionMeshes++;
                continue;
            }

            Mesh? mesh = meshInstance.Mesh;
            if (mesh is null)
                continue;

            meshes++;
            for (int surfaceIndex = 0; surfaceIndex < mesh.GetSurfaceCount(); surfaceIndex++)
            {
                surfaces++;
                Material? sourceMaterial = mesh.SurfaceGetMaterial(surfaceIndex);
                if (sourceMaterial is null)
                {
                    unassignedSurfaceDetails.Add(
                        $"{meshInstance.Name}[surface:{surfaceIndex}]: no imported source material");
                    continue;
                }

                if (!TryResolveMaterialCategory(
                    normalized, sourceMaterial.ResourceName, out string category))
                {
                    unassignedSurfaceDetails.Add(
                        $"{meshInstance.Name}[surface:{surfaceIndex}]: " +
                        $"name='{sourceMaterial.ResourceName}', path='{sourceMaterial.ResourcePath}'");
                    continue;
                }

                if (!materials.TryGetValue(category, out ShaderMaterial? overrideMaterial))
                {
                    overrideMaterial = CreateMaterial(
                        normalized, category, pbrShader, foliageShader, waterShader);
                    materials.Add(category, overrideMaterial);
                }

                meshInstance.SetSurfaceOverrideMaterial(surfaceIndex, overrideMaterial);
                applied++;

                switch (category)
                {
                    case "terrain": terrainCount++; break;
                    case "stone": stoneCount++; break;
                    case "wood": woodCount++; break;
                    case "metal": metalCount++; break;
                    case "crystal": crystalCount++; break;
                    case "foliage": foliageCount++; break;
                    case "water": waterCount++; break;
                }
            }
        }

        return new ApplicationSummary(
            meshes, surfaces, applied,
            terrainCount, stoneCount, woodCount, metalCount,
            crystalCount, foliageCount, waterCount, excludedCollisionMeshes,
            unassignedSurfaceDetails.ToArray());
    }

    public static IReadOnlyList<ShaderMaterial> CollectFoliageMaterials(Node3D artRoot)
    {
        if (artRoot is null || !GodotObject.IsInstanceValid(artRoot))
            throw new ArgumentException("A valid authored region art root is required.", nameof(artRoot));

        var result = new List<ShaderMaterial>();
        var seenInstanceIds = new HashSet<ulong>();
        foreach (MeshInstance3D meshInstance in FindDescendants<MeshInstance3D>(artRoot))
        {
            Mesh? mesh = meshInstance.Mesh;
            if (mesh is null)
                continue;

            for (int surfaceIndex = 0; surfaceIndex < mesh.GetSurfaceCount(); surfaceIndex++)
            {
                if (meshInstance.GetSurfaceOverrideMaterial(surfaceIndex) is not ShaderMaterial material ||
                    material.Shader?.ResourcePath != FoliageShaderPath ||
                    !seenInstanceIds.Add(material.GetInstanceId()))
                    continue;

                result.Add(material);
            }
        }

        return result;
    }

    private static ShaderMaterial CreateMaterial(
        string regionId,
        string category,
        Shader pbrShader,
        Shader foliageShader,
        Shader waterShader)
    {
        if (category == "water")
            return CreateWaterMaterial(regionId, waterShader);

        if (category == "foliage")
        {
            Texture2D albedo = LoadRequiredTexture(regionId, "foliage", "albedo");
            var foliage = new ShaderMaterial { Shader = foliageShader };
            foliage.SetShaderParameter("albedo_texture", albedo);
            foliage.SetShaderParameter("normal_texture", LoadRequiredTexture(regionId, "foliage", "normal"));
            foliage.SetShaderParameter("detail_normal_texture",
                LoadRequiredTexture(regionId, "foliage", "detail_normal"));
            foliage.SetShaderParameter("orm_texture", LoadRequiredTexture(regionId, "foliage", "orm"));
            foliage.SetShaderParameter("normal_strength", .85f);
            foliage.SetShaderParameter("detail_normal_strength", .16f);
            foliage.SetShaderParameter("wind_direction", RegionWindDirection(regionId));
            foliage.SetShaderParameter("wind_speed", RegionWindSpeed(regionId));
            foliage.SetShaderParameter("wind_strength", .052f);
            foliage.SetShaderParameter("blade_height", 4.8f);
            foliage.SetShaderParameter("player_bend_enabled", 0.0f);
            return foliage;
        }

        var material = new ShaderMaterial { Shader = pbrShader };
        material.SetShaderParameter("albedo_texture", LoadRequiredTexture(regionId, category, "albedo"));
        material.SetShaderParameter("normal_texture", LoadRequiredTexture(regionId, category, "normal"));
        material.SetShaderParameter("detail_normal_texture",
            LoadRequiredTexture(regionId, category, "detail_normal"));
        material.SetShaderParameter("orm_texture", LoadRequiredTexture(regionId, category, "orm"));

        float scale = category switch
        {
            "terrain" => .24f,
            "stone" => .22f,
            "wood" => .42f,
            "metal" => .30f,
            "crystal" => .32f,
            _ => .22f
        };
        material.SetShaderParameter("uv_scale", new Vector2(scale, scale));
        material.SetShaderParameter("detail_uv_scale", new Vector2(1.8f, 1.8f));
        material.SetShaderParameter("triplanar_sharpness", 4.2f);
        material.SetShaderParameter("normal_strength", category == "terrain" ? .9f : 1.0f);
        material.SetShaderParameter("detail_normal_strength", .18f);
        return material;
    }

    private static ShaderMaterial CreateWaterMaterial(string regionId, Shader waterShader)
    {
        var material = new ShaderMaterial { Shader = waterShader };
        (Color shallow, Color deep, Color foam, float absorption, float speed) = regionId switch
        {
            "verdant_reach" => (
                new Color(.10f, .43f, .48f), new Color(.008f, .052f, .095f),
                new Color(.68f, .85f, .78f), .17f, .34f),
            "ember_scar" => (
                new Color(.95f, .20f, .018f), new Color(.20f, .018f, .008f),
                new Color(1f, .48f, .16f), .08f, .21f),
            "drowned_mire" => (
                new Color(.095f, .30f, .22f), new Color(.008f, .055f, .05f),
                new Color(.42f, .62f, .39f), .22f, .26f),
            _ => (
                new Color(.12f, .38f, .52f), new Color(.012f, .07f, .14f),
                new Color(.7f, .86f, .94f), .18f, .30f)
        };

        material.SetShaderParameter("shallow_color", shallow);
        material.SetShaderParameter("deep_color", deep);
        material.SetShaderParameter("foam_color", foam);
        material.SetShaderParameter("depth_absorption", absorption);
        material.SetShaderParameter("wave_scale", regionId == "ember_scar" ? 3.8f : 2.8f);
        material.SetShaderParameter("wave_speed", speed);
        material.SetShaderParameter("normal_strength", regionId == "ember_scar" ? .022f : .035f);
        material.SetShaderParameter("foam_motion", .72f);
        return material;
    }

    private static Texture2D LoadRequiredTexture(string regionId, string category, string map)
    {
        string path = TexturePath(regionId, category, map);
        return GD.Load<Texture2D>(path) ??
            throw new InvalidOperationException($"Required mobile PBR texture failed to load: {path}");
    }

    private static Vector3 RegionWindDirection(string regionId) => regionId switch
    {
        "frostveil" => new Vector3(.54f, 0f, .84f),
        "drowned_mire" => new Vector3(.24f, 0f, .97f),
        "ember_scar" => new Vector3(.96f, 0f, .28f),
        "hollow_citadel" => new Vector3(.75f, 0f, .66f),
        _ => new Vector3(.82f, 0f, .42f)
    };

    private static float RegionWindSpeed(string regionId) => regionId switch
    {
        "frostveil" => 1.55f,
        "drowned_mire" => .78f,
        "ember_scar" => 1.3f,
        "hollow_citadel" => .94f,
        _ => 1.15f
    };

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;

        foreach (Node child in root.GetChildren())
        foreach (T nested in FindDescendants<T>(child))
            yield return nested;
    }
}
