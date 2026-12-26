using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public readonly record struct RegionalInteriorCacheProfile(
    string RegionId,
    string Name,
    float X,
    float SourceY,
    float FloorY,
    float Width,
    float Depth,
    Color LightColor);

/// <summary>
/// Authors the small, interactive treasure props that furnish every walk-in
/// room. This is a prop composer only: the region terrain, architecture and
/// collision continue to come exclusively from the preserved/derived Blender FBX
/// scenes. Each cache delegates rewards and persistence to WorldInteractable.
/// </summary>
public static class RegionalInteriorTreasureCacheComposer
{
    public static string GetBonusItemId(string? interiorName)
    {
        string name = interiorName ?? "";
        if (name.Contains("AshenArchive", StringComparison.Ordinal))
            return "item.vault_seal_key";
        if (name.Contains("VoidVault", StringComparison.Ordinal))
            return "item.ancient_key";
        return "";
    }

    public static int GetBonusItemQuantity(string? interiorName) =>
        string.IsNullOrWhiteSpace(GetBonusItemId(interiorName)) ? 0 : 1;

    public static int Attach(
        Node3D artRoot,
        string regionId,
        IEnumerable<RegionalInteriorCacheProfile> availableProfiles)
    {
        ArgumentNullException.ThrowIfNull(artRoot);
        ArgumentNullException.ThrowIfNull(availableProfiles);
        if (!GodotObject.IsInstanceValid(artRoot))
            throw new ArgumentException("Treasure caches require a valid imported region art root.", nameof(artRoot));

        string normalized = GameCatalog.NormalizeRegionId(regionId);
        RegionalInteriorCacheProfile[] profiles = availableProfiles
            .Where(profile => profile.RegionId == normalized)
            .ToArray();

        foreach (RegionalInteriorCacheProfile profile in profiles)
            AttachOne(artRoot, profile);

        return profiles.Length;
    }

    private static void AttachOne(Node3D artRoot, RegionalInteriorCacheProfile profile)
    {
        string roomToken = profile.Name.Replace("EOTR_", "", StringComparison.Ordinal)
            .ToLowerInvariant();
        string stableId = $"cache.interior.{profile.RegionId}.{roomToken}";

        string rewardItem = profile.RegionId switch
        {
            "verdant_reach" => "item.healing_herb",
            "ember_scar" => "item.ember_core",
            "frostveil" => "item.frost_essence",
            "drowned_mire" => "item.rift_shard",
            _ => "item.rift_shard"
        };
        int rewardQuantity = profile.RegionId switch
        {
            "verdant_reach" => 3,
            "ember_scar" => 2,
            "frostveil" => 2,
            "drowned_mire" => 3,
            _ => 3
        };
        int regionTier = Math.Max(0, Array.FindIndex(
            GameCatalog.Regions.ToArray(), region => region.Id == profile.RegionId));
        string bonusItem = GetBonusItemId(profile.Name);
        int bonusQuantity = GetBonusItemQuantity(profile.Name);
        int runeStepCount = GetRuneStepCount(profile.Name);
        string runePuzzleId = runeStepCount >= 2
            ? $"rune.interior.{profile.RegionId}.{roomToken}"
            : "";

        Color woodColor;
        Color metalColor;
        switch (profile.RegionId)
        {
            case "verdant_reach":
                woodColor = new Color(.24f, .115f, .047f);
                metalColor = new Color(.62f, .40f, .16f);
                break;
            case "ember_scar":
                woodColor = new Color(.19f, .073f, .036f);
                metalColor = new Color(.69f, .27f, .10f);
                break;
            case "frostveil":
                woodColor = new Color(.16f, .25f, .32f);
                metalColor = new Color(.66f, .78f, .88f);
                break;
            case "drowned_mire":
                woodColor = new Color(.09f, .17f, .13f);
                metalColor = new Color(.37f, .58f, .45f);
                break;
            default:
                woodColor = new Color(.13f, .075f, .17f);
                metalColor = new Color(.60f, .43f, .76f);
                break;
        }

        var wood = new StandardMaterial3D
        {
            AlbedoColor = woodColor,
            Metallic = .06f,
            Roughness = .78f
        };
        var iron = new StandardMaterial3D
        {
            AlbedoColor = metalColor,
            Metallic = .86f,
            Roughness = .29f
        };
        var sigil = new StandardMaterial3D
        {
            AlbedoColor = profile.LightColor,
            Metallic = .22f,
            Roughness = .21f,
            EmissionEnabled = true,
            Emission = profile.LightColor,
            EmissionEnergyMultiplier = 1.7f
        };

        var cache = new WorldInteractable
        {
            Name = "InteriorTreasureCache_" + roomToken,
            Kind = WorldInteractable.InteractableKind.Chest,
            Position = new Vector3(
                profile.X + profile.Width * .29f,
                profile.FloorY,
                -profile.SourceY - profile.Depth * .20f),
            CollisionMask = 0,
            HealingReward = 0f,
            EnergyReward = 0f
        };
        cache.ConfigureTreasureCache(
            stableId,
            rewardItem,
            rewardQuantity,
            55 + regionTier * 25,
            bonusItem,
            bonusQuantity,
            requiredRunePuzzleId: runePuzzleId,
            requiredRuneCount: runeStepCount);
        cache.AddToGroup("world_interior_treasure_cache");
        cache.SetMeta("eotr_interior_id", profile.Name);
        cache.AddChild(new CollisionShape3D
        {
            Name = "TreasureInteractionAndWorldCollision",
            Position = new Vector3(0f, .58f, 0f),
            Shape = new BoxShape3D { Size = new Vector3(1.55f, 1.3f, 1.25f) }
        });

        AddBox(cache, "ChestStonePlinth",
            new Vector3(1.47f, .12f, 1.06f), new Vector3(0f, .08f, 0f), iron);
        AddBox(cache, "ChestTimberBody",
            new Vector3(1.28f, .58f, .87f), new Vector3(0f, .42f, 0f), wood);
        AddBox(cache, "ChestFrontLowerBand",
            new Vector3(1.33f, .085f, .07f), new Vector3(0f, .24f, .47f), iron);
        AddBox(cache, "ChestFrontUpperBand",
            new Vector3(1.33f, .075f, .07f), new Vector3(0f, .60f, .47f), iron);
        AddBox(cache, "ChestLeftCornerIron",
            new Vector3(.085f, .68f, .93f), new Vector3(-.60f, .43f, 0f), iron);
        AddBox(cache, "ChestRightCornerIron",
            new Vector3(.085f, .68f, .93f), new Vector3(.60f, .43f, 0f), iron);

        var lid = new Node3D
        {
            Name = "ChestLid",
            Position = new Vector3(0f, .69f, -.40f)
        };
        cache.AddChild(lid);
        AddBox(lid, "ChestLidTimber",
            new Vector3(1.34f, .25f, .94f), new Vector3(0f, .12f, .40f), wood);
        AddBox(lid, "ChestLidFrontIron",
            new Vector3(1.36f, .065f, .075f), new Vector3(0f, .06f, .84f), iron);
        AddBox(lid, "ChestLidLeftIron",
            new Vector3(.075f, .06f, .92f), new Vector3(-.62f, .06f, .40f), iron);
        AddBox(lid, "ChestLidRightIron",
            new Vector3(.075f, .06f, .92f), new Vector3(.62f, .06f, .40f), iron);
        AddBox(cache, "ChestFrontLatch",
            new Vector3(.18f, .30f, .08f), new Vector3(0f, .57f, .51f), iron);
        AddBox(cache, "ChestRiftSigil",
            new Vector3(.12f, .12f, .07f), new Vector3(0f, .63f, .56f), sigil);

        if (runeStepCount >= 2)
            AttachRunePedestals(artRoot, profile, runePuzzleId, runeStepCount, sigil, iron);

        for (int rivet = 0; rivet < 4; rivet++)
        {
            float side = rivet % 2 == 0 ? -1f : 1f;
            float height = rivet < 2 ? .31f : .55f;
            AddBox(cache, "ChestRivet_" + rivet,
                new Vector3(.07f, .07f, .045f),
                new Vector3(side * .52f, height, .515f), sigil);
        }

        // Parent to the authored imported region root, before navigation baking:
        // the static collision is included as an obstacle on the floor plan.
        artRoot.AddChild(cache);
        GD.Print($"[EOTR][INTERIOR] Persistent cache '{stableId}' attached to {profile.Name}.");
    }

    /// <summary>
    /// Cave, dungeon and secret interiors receive a persistent ordered rune route.
    /// Ordinary houses keep their chest without an unnecessary puzzle.
    /// </summary>
    public static int GetRuneStepCount(string? interiorName)
    {
        string name = interiorName ?? "";
        if (name.Contains("AshenArchive", StringComparison.Ordinal) ||
            name.Contains("VoidVault", StringComparison.Ordinal) ||
            name.Contains("HollowKeepThroneHall", StringComparison.Ordinal) ||
            name.Contains("DrownedChapel", StringComparison.Ordinal))
            return 4;

        if (name.Contains("ObsidianMine", StringComparison.Ordinal) ||
            name.Contains("AshenForge", StringComparison.Ordinal) ||
            name.Contains("BlueglassCavern", StringComparison.Ordinal) ||
            name.Contains("RootboundCavern", StringComparison.Ordinal) ||
            name.Contains("SunkenFerry", StringComparison.Ordinal) ||
            name.Contains("WindwardMonastery", StringComparison.Ordinal) ||
            name.Contains("OuterOssuary", StringComparison.Ordinal))
            return 3;

        if (name.Contains("FallenWatchtower", StringComparison.Ordinal) ||
            name.Contains("OuterWatch", StringComparison.Ordinal) ||
            name.Contains("ObservatoryShelter", StringComparison.Ordinal))
            return 2;

        return 0;
    }

    private static void AttachRunePedestals(
        Node3D artRoot,
        RegionalInteriorCacheProfile profile,
        string puzzleId,
        int count,
        StandardMaterial3D runeMaterial,
        StandardMaterial3D baseMaterial)
    {
        float centerZ = -profile.SourceY;
        for (int index = 0; index < count; index++)
        {
            float progress = count <= 1 ? 0f : index / (float)(count - 1);
            float zOffset = Mathf.Lerp(-profile.Depth * .22f, profile.Depth * .22f, progress);
            float xOffset = -profile.Width * .29f +
                MathF.Sin(index * .9f) * profile.Width * .035f;

            var pedestal = new WorldInteractable
            {
                Name = $"RunePedestal_{profile.Name}_{index + 1}",
                Kind = WorldInteractable.InteractableKind.RunePedestal,
                Position = new Vector3(profile.X + xOffset, profile.FloorY, centerZ + zOffset),
                CollisionMask = 0
            };
            pedestal.ConfigureRunePedestal(puzzleId, index, count);
            pedestal.SetMeta("eotr_interior_id", profile.Name);
            pedestal.SetMeta("eotr_rune_sequence_index", index);
            pedestal.AddToGroup("world_interior_rune_pedestal");

            pedestal.AddChild(new CollisionShape3D
            {
                Name = "RuneInteractionShape",
                Position = new Vector3(0f, .55f, 0f),
                Shape = new CylinderShape3D { Radius = .62f, Height = 1.35f }
            });

            pedestal.AddChild(new MeshInstance3D
            {
                Name = "RuneStone",
                Position = new Vector3(0f, .32f, 0f),
                Mesh = new CylinderMesh
                {
                    TopRadius = .34f,
                    BottomRadius = .46f,
                    Height = .64f,
                    RadialSegments = 8
                },
                MaterialOverride = baseMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On
            });

            pedestal.AddChild(new MeshInstance3D
            {
                Name = "RuneGlow",
                Position = new Vector3(0f, .72f, 0f),
                Mesh = new CylinderMesh
                {
                    TopRadius = .22f,
                    BottomRadius = .22f,
                    Height = .035f,
                    RadialSegments = 12
                },
                MaterialOverride = runeMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            artRoot.AddChild(pedestal);
        }

        GD.Print($"[EOTR][INTERIOR] Rune puzzle '{puzzleId}' composed with {count} ordered pedestals.");
    }

    private static void AddBox(
        Node parent, string name, Vector3 size, Vector3 position, Material material)
    {
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = new BoxMesh { Size = size },
            Position = position,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On
        });
    }
}
