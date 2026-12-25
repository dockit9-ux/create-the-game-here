using Godot;

namespace EchoesOfTheRift.World;

/// <summary>
/// Maps every authored world region to its runtime wrapper, Blender-derived art
/// scene and immutable original FBX inputs. Presence is verified from resources;
/// a catalogue entry alone never unlocks a region.
/// </summary>
public sealed record RegionSceneDefinition(
    string Id,
    string WrapperScenePath,
    string ArtScenePath,
    string SourceFolder,
    string SourcePrefix);

public static class RegionSceneCatalog
{
    private static readonly IReadOnlyDictionary<string, RegionSceneDefinition> Definitions =
        new Dictionary<string, RegionSceneDefinition>(StringComparer.Ordinal)
        {
            ["verdant_reach"] = new(
                "verdant_reach",
                "res://scenes/regions/verdant_reach.tscn",
                "res://scenes/generated/regions/EOTR_VerdantReach_Art.tscn",
                "res://art/verdant_reach/",
                "EOTR_VerdantReach"),

            ["ember_scar"] = new(
                "ember_scar",
                "res://scenes/regions/ember_scar.tscn",
                "res://scenes/generated/regions/EOTR_EmberScar_AAA_Art.tscn",
                "res://art/regions_aaa/ember_scar/",
                "EOTR_EmberScar_AAA"),

            ["frostveil"] = new(
                "frostveil",
                "res://scenes/regions/frostveil.tscn",
                "res://scenes/generated/regions/EOTR_Frostveil_AAA_Art.tscn",
                "res://art/regions_aaa/frostveil/",
                "EOTR_Frostveil_AAA"),

            ["drowned_mire"] = new(
                "drowned_mire",
                "res://scenes/regions/drowned_mire.tscn",
                "res://scenes/generated/regions/EOTR_DrownedMire_AAA_Art.tscn",
                "res://art/regions_aaa/drowned_mire/",
                "EOTR_DrownedMire_AAA"),

            ["hollow_citadel"] = new(
                "hollow_citadel",
                "res://scenes/regions/hollow_citadel.tscn",
                "res://scenes/generated/regions/EOTR_HollowCitadel_AAA_Art.tscn",
                "res://art/regions_aaa/hollow_citadel/",
                "EOTR_HollowCitadel_AAA")
        };

    public static bool TryGetDefinition(string regionId, out RegionSceneDefinition definition)
    {
        string normalized = EchoesOfTheRift.Core.GameCatalog.NormalizeRegionId(regionId);
        return Definitions.TryGetValue(normalized, out definition!);
    }

    public static bool TryGetScenePath(string regionId, out string scenePath)
    {
        if (TryGetDefinition(regionId, out RegionSceneDefinition definition))
        {
            scenePath = definition.WrapperScenePath;
            return true;
        }

        scenePath = "";
        return false;
    }

    public static bool TryGetArtScenePath(string regionId, out string artScenePath)
    {
        if (TryGetDefinition(regionId, out RegionSceneDefinition definition))
        {
            artScenePath = definition.ArtScenePath;
            return true;
        }

        artScenePath = "";
        return false;
    }

    public static bool HasScene(string regionId) =>
        TryGetScenePath(regionId, out string path) &&
        ResourceLoader.Exists(path, "PackedScene");

    public const int SpatialChunksPerAxis = 4;

    /// <summary>
    /// Blender's positive source Y axis becomes negative Godot Z on FBX import.
    /// Runtime cell rows are therefore the vertical mirror of source FBX rows.
    /// </summary>
    public static int GetSourceBlenderCellY(int godotCellY)
    {
        if (godotCellY < 0 || godotCellY >= SpatialChunksPerAxis)
            throw new ArgumentOutOfRangeException(nameof(godotCellY));
        return SpatialChunksPerAxis - 1 - godotCellY;
    }

    public static bool TryGetChunkScenePath(
        string regionId, int cellX, int cellY, out string scenePath)
    {
        scenePath = "";
        if (cellX < 0 || cellX >= SpatialChunksPerAxis ||
            cellY < 0 || cellY >= SpatialChunksPerAxis ||
            !TryGetDefinition(regionId, out RegionSceneDefinition definition) ||
            definition.Id == "verdant_reach")
            return false;

        int sourceCellY = GetSourceBlenderCellY(cellY);
        string folder = "res://scenes/generated/regions/" + definition.Id + "/chunks/";
        scenePath = folder + $"{definition.SourcePrefix}_Chunk_X{cellX}_Y{sourceCellY}.tscn";
        return true;
    }

    public static bool HasSpatialChunks(string regionId)
    {
        if (!TryGetDefinition(regionId, out RegionSceneDefinition definition) ||
            definition.Id == "verdant_reach")
            return false;

        for (int cellY = 0; cellY < SpatialChunksPerAxis; cellY++)
        {
            for (int cellX = 0; cellX < SpatialChunksPerAxis; cellX++)
            {
                if (!TryGetChunkScenePath(definition.Id, cellX, cellY, out string path) ||
                    !ResourceLoader.Exists(path, "PackedScene"))
                    return false;
            }
        }

        return true;
    }

    public static bool HasOriginalAssets(string regionId)
    {
        if (!TryGetDefinition(regionId, out RegionSceneDefinition definition))
            return false;

        string[] required =
        [
            definition.SourcePrefix + "_Environment_LOD0.fbx",
            definition.SourcePrefix + "_Environment_LOD1.fbx",
            definition.SourcePrefix + "_Environment_LOD2.fbx",
            definition.SourcePrefix + "_TerrainCollision.fbx"
        ];

        bool baseAssetsPresent = required.All(name =>
            ResourceLoader.Exists(definition.SourceFolder + name)) &&
            ResourceLoader.Exists(definition.ArtScenePath, "PackedScene");
        bool willowhavenHallPresent = definition.Id != "verdant_reach" ||
            ResourceLoader.Exists(
                "res://art/verdant_reach/EOTR_VerdantReach_WillowhavenElderHall.fbx",
                "PackedScene");
        bool citadelStoryGatePresent = definition.Id != "hollow_citadel" ||
            RegionalStoryGateComposer.HasOriginalArtAssets;
        return baseAssetsPresent && willowhavenHallPresent &&
            citadelStoryGatePresent &&
            (definition.Id == "verdant_reach" || HasSpatialChunks(definition.Id));
    }
}
