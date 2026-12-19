using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public enum RegionalActivityType
{
    RiftBreach,
    HiddenRelic,
    LandmarkHoldout,
    WeatherCrisis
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
    Color ThemeColor,
    string[]? RequiredWeatherIds = null,
    string LinkedQuestId = "");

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

    private static readonly RegionalActivityDefinition[] WeatherEvents = CreateWeatherEvents();

    private static readonly IReadOnlyList<RegionalActivityDefinition> Definitions =
        Array.AsReadOnly(GameCatalog.MapLocations
            .Where(IsActivityLocation)
            .Select(Create)
            .Concat(WeatherEvents)
            .OrderBy(item => Array.FindIndex(
                GameCatalog.Regions.ToArray(), region => region.Id == item.RegionId))
            .ThenBy(item => item.LocationId, StringComparer.Ordinal)
            .ToArray());

    public static IReadOnlyList<RegionalActivityDefinition> All => Definitions;
    public static int Total => Definitions.Count;
    public static int TotalWaves => Definitions.Sum(item => item.Waves.Length);
    public static int WeatherEventCount => WeatherEvents.Length;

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

    public static string VillageProtectedFlag(string regionId) =>
        "world.village_protected." + GameCatalog.NormalizeRegionId(regionId);

    public static bool IsWeatherEligible(
        RegionalActivityDefinition definition, string weatherId) =>
        definition.RequiredWeatherIds is null ||
        definition.RequiredWeatherIds.Length == 0 ||
        definition.RequiredWeatherIds.Contains(
            string.IsNullOrWhiteSpace(weatherId) ? "" : weatherId.Trim().ToLowerInvariant(),
            StringComparer.Ordinal);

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
            if (activity.Type == RegionalActivityType.WeatherCrisis)
            {
                RegionDefinition? region = GameCatalog.Regions.FirstOrDefault(
                    item => item.Id == activity.RegionId);
                if (location is null || location.Kind != MapLocationKind.Village)
                    failures.Add("weather crisis must be anchored to an authored village: " + activity.LocationId);
                if (region is null || activity.RequiredWeatherIds is null ||
                    activity.RequiredWeatherIds.Length == 0 ||
                    activity.RequiredWeatherIds.Any(weather =>
                        !region.Weather.Contains(weather, StringComparer.Ordinal)))
                    failures.Add("weather crisis has a weather profile outside its region: " + activity.Id);

                if (string.IsNullOrWhiteSpace(activity.LinkedQuestId) ||
                    !GameCatalog.Quests.TryGetValue(activity.LinkedQuestId, out QuestDefinition? eventQuest))
                    failures.Add("weather crisis has no linked side quest: " + activity.Id);
                else if (!eventQuest.Objectives.Any(objective =>
                        objective.SignalId == "world.regional_event.started.region." + activity.RegionId) ||
                    !eventQuest.Objectives.Any(objective =>
                        objective.SignalId == VillageProtectedFlag(activity.RegionId)))
                    failures.Add("weather crisis side quest does not track both start and village protection: " + activity.Id);
            }
            else if (location is null || !IsActivityLocation(location))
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
            int crisisCount = ForRegion(region.Id).Count(
                item => item.Type == RegionalActivityType.WeatherCrisis);
            if (count < 4)
                failures.Add($"region '{region.Id}' has only {count} playable world activities");
            if (crisisCount != 1)
                failures.Add($"region '{region.Id}' must have exactly one weather crisis event");
        }

        issues = failures.Distinct(StringComparer.Ordinal).ToArray();
        return issues.Length == 0 && Definitions.Count >= 19 && WeatherEvents.Length == 5;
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
            RegionalActivityType.WeatherCrisis => "نجدة القرية: " + location.NameAr,
            _ => "الصمود عند: " + location.NameAr
        };
        string englishName = type switch
        {
            RegionalActivityType.RiftBreach => "Rift Breach: " + location.NameEn,
            RegionalActivityType.HiddenRelic => "Forgotten Relic: " + location.NameEn,
            RegionalActivityType.WeatherCrisis => "Village Under Threat: " + location.NameEn,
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

    private static RegionalActivityDefinition[] CreateWeatherEvents() =>
    [
        CreateWeatherEvent(
            "event.verdant.willowhaven_storm", "verdant_reach", "loc.verdant.willowhaven", "quest.event.verdant.willowhaven_storm",
            "عاصفة الجذور", "Roots in the Storm",
            "هاجمت كائنات الصدع ويلوهيفن مع هطول المطر. احمِ الأهالي وأعد صفاء ينابيع الغابة.",
            "Rift creatures have struck Willowhaven as the rain falls. Protect the villagers and restore the forest springs.",
            ["rain", "fog", "wind"],
            [["stalker", "lurker"], ["brute", "rift_hunter"]],
            "item.healing_herb", 4, 85, 110),

        CreateWeatherEvent(
            "event.ember.ashfall_rescue", "ember_scar", "loc.ember.ashfall_camp", "quest.event.ember.ashfall_rescue",
            "نجدة مخيم الرماد", "Rescue at Ashfall",
            "تخفي سحابة الرماد المهاجمين حول المخيم. افتح طريق الإخلاء وأوقف موجة الجمر.",
            "Ashfall hides the attackers around the camp. Open the evacuation route and stop the ember assault.",
            ["volcanic_ash", "heat_haze"],
            [["riftling", "brute"], ["arcanist", "elite_guard"]],
            "item.ember_core", 2, 120, 150),

        CreateWeatherEvent(
            "event.frost.frostholm_whiteout", "frostveil", "loc.frost.frostholm_refuge", "quest.event.frost.frostholm_whiteout",
            "نداء فروستهولم", "Frostholm's Distress Call",
            "ضاعت دورية الحراس في العاصفة البيضاء ووصلت المخلوقات إلى الملاذ. أنقذ الناجين.",
            "The wardens' patrol vanished in the whiteout and creatures reached the refuge. Rescue the survivors.",
            ["snow", "blizzard"],
            [["wraith", "skyrake"], ["arcanist", "elite_guard"]],
            "item.frost_essence", 2, 145, 180),

        CreateWeatherEvent(
            "event.mire.reedwater_lanterns", "drowned_mire", "loc.mire.reedwater_landing", "quest.event.mire.reedwater_lanterns",
            "فوانيس ريدووتر", "The Reedwater Lanterns",
            "يقترب الضباب السام من المرسى ويهدد آخر طريق آمن. أعد إشعال الفوانيس وطهّر الرصيف.",
            "Toxic mist is closing around the landing and threatening the last safe route. Relight the lanterns and clear the docks.",
            ["fog", "toxic_mist", "rain"],
            [["lurker", "stalker"], ["ranger", "rift_hunter"]],
            "item.rift_shard", 3, 175, 210),

        CreateWeatherEvent(
            "event.citadel.last_vigil_breach", "hollow_citadel", "loc.citadel.last_vigil", "quest.event.citadel.last_vigil_siege",
            "الحصار الأخير", "The Last Vigil Siege",
            "فتح الكسوف صدعًا فوق مأوى الحراسة الأخيرة. اصمد أمام الموجات الثلاث قبل سقوط الملاذ.",
            "The eclipse opened a Rift above the Last Vigil refuge. Hold against three waves before the sanctuary falls.",
            ["rift_storm", "eclipse"],
            [["wraith", "elite_guard"], ["brute", "rift_hunter"], ["arcanist", "elite_guard"]],
            "item.rift_shard", 4, 230, 280)
    ];

    private static RegionalActivityDefinition CreateWeatherEvent(
        string id,
        string regionId,
        string locationId,
        string linkedQuestId,
        string nameArabic,
        string nameEnglish,
        string descriptionArabic,
        string descriptionEnglish,
        string[] requiredWeatherIds,
        string[][] waves,
        string rewardItemId,
        int rewardItemCount,
        int currencyReward,
        int experienceReward)
    {
        return new RegionalActivityDefinition(
            id,
            regionId,
            locationId,
            RegionalActivityType.WeatherCrisis,
            nameArabic,
            nameEnglish,
            descriptionArabic,
            descriptionEnglish,
            waves,
            rewardItemId,
            rewardItemCount,
            currencyReward,
            experienceReward,
            ResolveThemeColor(regionId),
            requiredWeatherIds,
            linkedQuestId);
    }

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
