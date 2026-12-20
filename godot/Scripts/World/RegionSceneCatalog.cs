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
                "res://scenes/generated/regions/EOTR_EmberScar_Art.tscn",
                "res://art/regions/ember_scar/",
                "EOTR_EmberScar"),

            ["frostveil"] = new(
                "frostveil",
                "res://scenes/regions/frostveil.tscn",
                "res://scenes/generated/regions/EOTR_Frostveil_Art.tscn",
                "res://art/regions/frostveil/",
                "EOTR_Frostveil"),

            ["drowned_mire"] = new(
                "drowned_mire",
                "res://scenes/regions/drowned_mire.tscn",
                "res://scenes/generated/regions/EOTR_DrownedMire_Art.tscn",
                "res://art/regions/drowned_mire/",
                "EOTR_DrownedMire"),

            ["hollow_citadel"] = new(
                "hollow_citadel",
                "res://scenes/regions/hollow_citadel.tscn",
                "res://scenes/generated/regions/EOTR_HollowCitadel_Art.tscn",
                "res://art/regions/hollow_citadel/",
                "EOTR_HollowCitadel")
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

        string landmarkPath =
            $"res://art/regions/{definition.Id}/{definition.SourcePrefix}_Landmarks.fbx";
        string interiorPath =
            $"res://art/regions/{definition.Id}/{definition.SourcePrefix}_Interiors.fbx";

        return required.All(name =>
            ResourceLoader.Exists(definition.SourceFolder + name)) &&
            ResourceLoader.Exists(landmarkPath, "PackedScene") &&
            ResourceLoader.Exists(interiorPath, "PackedScene") &&
            ResourceLoader.Exists(definition.ArtScenePath, "PackedScene") &&
            EchoesOfTheRift.Systems.MobilePbrMaterialFactory.HasCompleteTextureLibrary(definition.Id);
    }
}
