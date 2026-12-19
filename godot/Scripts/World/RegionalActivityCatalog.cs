using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public enum RegionalActivityType
{
    RiftBreach,
    HiddenRelic,
    LandmarkHoldout
}

public sealed record RegionalActivityDefinition(
    string Id,
    string RegionId,
    string LocationId,
    RegionalActivityType Type,
    string NameArabic,
    string NameEnglish,
    string DescriptionArabic,
    string DescriptionEnglish,
    string[][] Waves,
    string RewardItemId,
    int RewardItemCount,
    int CurrencyReward,
    int ExperienceReward,
    Color ThemeColor);

/// <summary>
/// Turns authored, discoverable world landmarks into persistent playable
/// activities. The catalogue deliberately uses the existing hand-authored map
/// locations instead of scattering anonymous procedural encounters.
/// </summary>
public static class RegionalActivityCatalog
{
    private static readonly IReadOnlyDictionary<string, string[]> RegionalEnemyFamilies =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["verdant_reach"] = ["riftling", "stalker", "ranger", "lurker", "elite_guard", "rift_hunter"],
            ["ember_scar"] = ["riftling", "brute", "stalker", "rift_hunter", "elite_guard", "arcanist"],
            ["frostveil"] = ["wraith", "skyrake", "arcanist", "ranger", "elite_guard", "rift_hunter"],
            ["drowned_mire"] = ["lurker", "arcanist", "stalker", "ranger", "elite_guard", "rift_hunter"],
            ["hollow_citadel"] = ["wraith", "rift_hunter", "arcanist", "lurker", "elite_guard", "brute"]
        };

    private static readonly IReadOnlyList<RegionalActivityDefinition> Definitions =
        Array.AsReadOnly(GameCatalog.MapLocations
            .Where(IsActivityLocation)
            .Select(Create)
            .OrderBy(item => Array.FindIndex(
                GameCatalog.Regions.ToArray(), region => region.Id == item.RegionId))
            .ThenBy(item => item.LocationId, StringComparer.Ordinal)
            .ToArray());

    public static IReadOnlyList<RegionalActivityDefinition> All => Definitions;
    public static int Total => Definitions.Count;
    public static int TotalWaves => Definitions.Sum(item => item.Waves.Length);

    public static IReadOnlyList<RegionalActivityDefinition> ForRegion(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        return Definitions.Where(item => item.RegionId == id).ToArray();
    }

    public static bool TryGet(string activityId, out RegionalActivityDefinition definition)
    {
        definition = Definitions.FirstOrDefault(item =>
            string.Equals(item.Id, activityId, StringComparison.Ordinal))!;
        return definition is not null;
    }

    public static string CompletedFlag(string activityId) =>
        "world_activity_completed." + activityId;

    public static string PendingRewardFlag(string activityId) =>
        "world_activity_pending." + activityId;

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (RegionalActivityDefinition activity in Definitions)
        {
            if (!seenIds.Add(activity.Id))
                failures.Add("duplicate activity id: " + activity.Id);

            MapLocationDefinition? location = GameCatalog.MapLocations.FirstOrDefault(
                item => item.Id == activity.LocationId && item.RegionId == activity.RegionId);
            if (location is null || !IsActivityLocation(location))
                failures.Add("missing or unsupported map location: " + activity.LocationId);

            if (!RegionalEnemyFamilies.ContainsKey(activity.RegionId))
                failures.Add("missing regional enemy family: " + activity.RegionId);

            if (activity.Waves.Length < 2 ||
                activity.Waves.Any(wave => wave is null || wave.Length == 0))
                failures.Add("activity has an incomplete wave plan: " + activity.Id);

            foreach (string enemyId in activity.Waves.SelectMany(wave => wave))
            {
                if (!GameCatalog.Enemies.ContainsKey(enemyId) || !ActorSceneCatalog.HasEnemy(enemyId))
                    failures.Add($"activity '{activity.Id}' references unavailable enemy '{enemyId}'");
            }

            if (!GameCatalog.Items.ContainsKey(activity.RewardItemId) ||
                activity.RewardItemCount <= 0 ||
                activity.CurrencyReward <= 0 ||
                activity.ExperienceReward <= 0)
                failures.Add("activity has invalid rewards: " + activity.Id);
        }

        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            int count = ForRegion(region.Id).Count;
            if (count < 3)
                failures.Add($"region '{region.Id}' has only {count} playable exploration activities");
        }

        issues = failures.Distinct(StringComparer.Ordinal).ToArray();
        return issues.Length == 0 && Definitions.Count >= 20;
    }

    private static bool IsActivityLocation(MapLocationDefinition location) =>
        location.Kind is MapLocationKind.Landmark or MapLocationKind.Cave or
            MapLocationKind.Dungeon or MapLocationKind.Secret;

    private static RegionalActivityDefinition Create(MapLocationDefinition location)
    {
        RegionalActivityType type = location.Kind switch
        {
            MapLocationKind.Cave or MapLocationKind.Dungeon => RegionalActivityType.RiftBreach,
            MapLocationKind.Secret => RegionalActivityType.HiddenRelic,
            _ => RegionalActivityType.LandmarkHoldout
        };

        string[] family = RegionalEnemyFamilies.GetValueOrDefault(
            location.RegionId, RegionalEnemyFamilies["verdant_reach"]);
        string[][] waves = BuildWaves(type, family);
        int regionTier = Math.Max(0, Array.FindIndex(
            GameCatalog.Regions.ToArray(), region => region.Id == location.RegionId));

        (string itemId, int itemCount) = location.RegionId switch
        {
            "verdant_reach" => ("item.healing_herb", type == RegionalActivityType.HiddenRelic ? 3 : 2),
            "ember_scar" => ("item.ember_core", type == RegionalActivityType.HiddenRelic ? 2 : 1),
            "frostveil" => ("item.frost_essence", type == RegionalActivityType.HiddenRelic ? 2 : 1),
            "drowned_mire" => ("item.rift_shard", type == RegionalActivityType.HiddenRelic ? 2 : 1),
            _ => ("item.rift_shard", type == RegionalActivityType.HiddenRelic ? 3 : 2)
        };

        string arabicName = type switch
        {
            RegionalActivityType.RiftBreach => "صدع متفجر: " + location.NameAr,
            RegionalActivityType.HiddenRelic => "أثر منسي: " + location.NameAr,
            _ => "الصمود عند: " + location.NameAr
        };
        string englishName = type switch
        {
            RegionalActivityType.RiftBreach => "Rift Breach: " + location.NameEn,
            RegionalActivityType.HiddenRelic => "Forgotten Relic: " + location.NameEn,
            _ => "Last Stand: " + location.NameEn
        };

        return new RegionalActivityDefinition(
            "activity." + location.Id,
            location.RegionId,
            location.Id,
            type,
            arabicName,
            englishName,
            "طهّر الموقع من الكائنات المتصدعة واستعد الأثر الذي يحمي المنطقة.",
            "Clear the Rift-corrupted creatures and recover the relic protecting this region.",
            waves,
            itemId,
            itemCount,
            45 + regionTier * 35 + (type == RegionalActivityType.RiftBreach ? 20 : 0),
            55 + regionTier * 45 + (type == RegionalActivityType.RiftBreach ? 25 : 0),
            ResolveThemeColor(location.RegionId));
    }

    private static string[][] BuildWaves(RegionalActivityType type, string[] family) =>
        type switch
        {
            RegionalActivityType.RiftBreach =>
            [
                [family[0], family[1]],
                [family[2], family[3]],
                [family[4], family[5]]
            ],
            RegionalActivityType.HiddenRelic =>
            [
                [family[1], family[2]],
                [family[4], family[5]]
            ],
            _ =>
            [
                [family[0], family[2], family[3]],
                [family[4], family[1]]
            ]
        };

    private static Color ResolveThemeColor(string regionId) => regionId switch
    {
        "verdant_reach" => new Color(.28f, .94f, .48f, 1f),
        "ember_scar" => new Color(1f, .30f, .09f, 1f),
        "frostveil" => new Color(.32f, .78f, 1f, 1f),
        "drowned_mire" => new Color(.32f, .84f, .53f, 1f),
        "hollow_citadel" => new Color(.72f, .28f, 1f, 1f),
        _ => Colors.White
    };
}
