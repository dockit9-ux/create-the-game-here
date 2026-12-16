using Godot;

namespace EchoesOfTheRift.World;

/// <summary>
/// Explicit scene registry for the five authored world regions. A registry entry
/// is not proof that the scene or its original art exists; callers must verify
/// ResourceLoader.Exists and region-specific source assets before entering it.
/// </summary>
public static class RegionSceneCatalog
{
    private static readonly IReadOnlyDictionary<string, string> ScenePaths =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["verdant_reach"] = "res://scenes/regions/verdant_reach.tscn",
            ["ember_scar"] = "res://scenes/regions/ember_scar.tscn",
            ["frostveil"] = "res://scenes/regions/frostveil.tscn",
            ["drowned_mire"] = "res://scenes/regions/drowned_mire.tscn",
            ["hollow_citadel"] = "res://scenes/regions/hollow_citadel.tscn"
        };

    public static bool TryGetScenePath(string regionId, out string scenePath)
    {
        string normalized = EchoesOfTheRift.Core.GameCatalog.NormalizeRegionId(regionId);
        return ScenePaths.TryGetValue(normalized, out scenePath!);
    }

    public static bool HasScene(string regionId)
    {
        return TryGetScenePath(regionId, out string path) &&
            ResourceLoader.Exists(path, "PackedScene");
    }
}
