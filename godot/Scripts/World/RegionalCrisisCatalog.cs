using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public sealed record RegionalCrisisDefinition(
    string Id,
    string RegionId,
    Vector3 Anchor,
    string NameArabic,
    string NameEnglish,
    IReadOnlyList<string[]> Waves,
    int ExperienceReward,
    int CurrencyReward);

/// <summary>
/// Fifteen optional, one-time regional crises. Every event is a three-wave fight
/// assembled exclusively from the preserved original rigged enemy actors.
/// </summary>
public static class RegionalCrisisCatalog
{
    private static readonly RegionalCrisisDefinition[] Definitions =
    [
        new("crisis.verdant.rootfall", "verdant_reach", new(-31, 0, -25),
            "سقوط الجذور", "Rootfall Breach",
            [
                ["stalker", "riftling", "lurker"],
                ["ranger", "elite_guard", "riftling"],
                ["elite_guard", "rift_hunter", "wraith"]
            ], 380, 190),
        new("crisis.verdant.willow_wake", "verdant_reach", new(31, 0, 26),
            "صحوة الصفصاف", "Willow Wake",
            [
                ["lurker", "stalker", "riftling"],
                ["wraith", "ranger", "rift_hunter"],
                ["elite_guard", "lurker", "arcanist"]
            ], 420, 210),
        new("crisis.verdant.ancient_watch", "verdant_reach", new(-30, 0, 29),
            "حراسة المراقب القديم", "Ancient Watch",
            [
                ["ranger", "riftling", "stalker"],
                ["elite_guard", "brute", "riftling"],
                ["rift_hunter", "elite_guard", "wraith"]
            ], 450, 225),

        new("crisis.ember.ashfall", "ember_scar", new(-31, 0, -27),
            "رماد متساقط", "Ashfall Incursion",
            [
                ["brute", "riftling", "stalker"],
                ["elite_guard", "rift_hunter", "arcanist"],
                ["brute", "elite_guard", "rift_hunter"]
            ], 520, 260),
        new("crisis.ember.glass_storm", "ember_scar", new(31, 0, 27),
            "عاصفة الزجاج", "Glassstorm",
            [
                ["rift_hunter", "stalker", "brute"],
                ["arcanist", "elite_guard", "riftling"],
                ["elite_guard", "brute", "arcanist"]
            ], 560, 280),
        new("crisis.ember.iron_oath", "ember_scar", new(-30, 0, 30),
            "قسم الحديد", "Iron Oath",
            [
                ["elite_guard", "riftling", "brute"],
                ["rift_hunter", "arcanist", "brute"],
                ["elite_guard", "elite_guard", "rift_hunter"]
            ], 600, 300),

        new("crisis.frost.whiteout", "frostveil", new(-31, 0, -27),
            "العماء الأبيض", "Whiteout Breach",
            [
                ["skyrake", "wraith", "ranger"],
                ["arcanist", "elite_guard", "skyrake"],
                ["elite_guard", "wraith", "rift_hunter"]
            ], 620, 310),
        new("crisis.frost.blueglass", "frostveil", new(31, 0, 27),
            "زجاج أزرق", "Blueglass Surge",
            [
                ["wraith", "skyrake", "riftling"],
                ["ranger", "arcanist", "elite_guard"],
                ["rift_hunter", "elite_guard", "arcanist"]
            ], 650, 325),
        new("crisis.frost.last_shelter", "frostveil", new(-30, 0, 30),
            "الملاذ الأخير", "Last Shelter",
            [
                ["ranger", "wraith", "skyrake"],
                ["elite_guard", "rift_hunter", "wraith"],
                ["elite_guard", "arcanist", "rift_hunter"]
            ], 690, 345),

        new("crisis.mire.black_tide", "drowned_mire", new(-31, 0, -27),
            "المد الأسود", "Black Tide",
            [
                ["lurker", "stalker", "arcanist"],
                ["rift_hunter", "wraith", "lurker"],
                ["elite_guard", "arcanist", "rift_hunter"]
            ], 740, 370),
        new("crisis.mire.sunken_bells", "drowned_mire", new(31, 0, 27),
            "الأجراس الغارقة", "Sunken Bells",
            [
                ["wraith", "lurker", "riftling"],
                ["arcanist", "rift_hunter", "stalker"],
                ["elite_guard", "wraith", "arcanist"]
            ], 780, 390),
        new("crisis.mire.poisoned_reeds", "drowned_mire", new(-30, 0, 30),
            "القصب المسموم", "Poisoned Reeds",
            [
                ["lurker", "arcanist", "stalker"],
                ["rift_hunter", "wraith", "arcanist"],
                ["elite_guard", "rift_hunter", "lurker"]
            ], 820, 410),

        new("crisis.citadel.broken_court", "hollow_citadel", new(-31, 0, -27),
            "البلاط المحطم", "Broken Court",
            [
                ["elite_guard", "brute", "wraith"],
                ["rift_hunter", "arcanist", "elite_guard"],
                ["elite_guard", "brute", "rift_hunter"]
            ], 900, 450),
        new("crisis.citadel.ashen_archive", "hollow_citadel", new(31, 0, 27),
            "أرشيف الرماد", "Ashen Archive",
            [
                ["arcanist", "wraith", "riftling"],
                ["elite_guard", "rift_hunter", "arcanist"],
                ["brute", "elite_guard", "wraith"]
            ], 960, 480),
        new("crisis.citadel.final_watch", "hollow_citadel", new(-30, 0, 30),
            "الحراسة الأخيرة", "The Final Watch",
            [
                ["rift_hunter", "elite_guard", "wraith"],
                ["arcanist", "brute", "elite_guard"],
                ["elite_guard", "rift_hunter", "brute"]
            ], 1050, 525)
    ];

    public static IReadOnlyList<RegionalCrisisDefinition> All => Definitions;

    public static IReadOnlyList<RegionalCrisisDefinition> ForRegion(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        return Definitions.Where(item => item.RegionId == id).ToArray();
    }

    public static bool TryGet(string crisisId, out RegionalCrisisDefinition definition)
    {
        definition = Definitions.FirstOrDefault(item => item.Id == crisisId)!;
        return definition is not null;
    }

    public static bool IsValid(out string reason, bool requireOriginalActorScenes = true)
    {
        reason = "";
        if (Definitions.Length != 15 ||
            Definitions.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != Definitions.Length)
        {
            reason = "The regional crisis catalogue must contain 15 unique events.";
            return false;
        }

        string[] regions =
            ["verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"];
        foreach (string regionId in regions)
        {
            RegionalCrisisDefinition[] events = Definitions.Where(item => item.RegionId == regionId).ToArray();
            if (events.Length != 3)
            {
                reason = $"Region '{regionId}' must contain three regional crises.";
                return false;
            }

            foreach (RegionalCrisisDefinition crisis in events)
            {
                if (crisis.Waves is null || crisis.Waves.Count != 3 ||
                    crisis.Waves.Any(wave => wave is null || wave.Length != 3) ||
                    crisis.ExperienceReward <= 0 || crisis.CurrencyReward <= 0)
                {
                    reason = $"Crisis '{crisis.Id}' must define three complete waves and positive rewards.";
                    return false;
                }

                foreach (string enemyId in crisis.Waves.SelectMany(wave => wave))
                {
                    if (!GameCatalog.Enemies.ContainsKey(enemyId))
                    {
                        reason = $"Crisis '{crisis.Id}' references unknown enemy '{enemyId}'.";
                        return false;
                    }

                    if (requireOriginalActorScenes && !ActorSceneCatalog.HasEnemy(enemyId))
                    {
                        reason = $"Crisis '{crisis.Id}' requires missing original actor '{enemyId}'.";
                        return false;
                    }
                }
            }
        }

        return true;
    }
}
