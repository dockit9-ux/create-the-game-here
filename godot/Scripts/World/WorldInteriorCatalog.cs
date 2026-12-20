using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public sealed record WorldInteriorDefinition(
    string Id,
    string RegionId,
    string NameArabic,
    string NameEnglish,
    string Kind,
    Vector3 Center)
{
    public Vector3 SpawnPosition => Center + new Vector3(0, 1.1f, 1.6f);
    public Vector3 ExitPortalPosition => Center + new Vector3(0, 1.0f, 6.0f);
}

public static class WorldInteriorCatalog
{
    private static readonly WorldInteriorDefinition[] Definitions =
    [
        new("loc.verdant.mira", "verdant_reach", "مخيم ميرا", "Mira's Camp", "camp", new(220, 0, 220)),
        new("loc.verdant.rootbound_cavern", "verdant_reach", "كهف الجذور", "Rootbound Cavern", "cavern", new(280, 0, 220)),
        new("loc.verdant.watchtower", "verdant_reach", "برج الحارس", "Sentinel Watchtower", "watchtower", new(220, 0, 280)),
        new("loc.verdant.willowhaven", "verdant_reach", "نُزل ويلوهِيفن", "Willowhaven Inn", "village", new(280, 0, 280)),

        new("loc.ember.obsidian_mine", "ember_scar", "منجم الأوبسيديان", "Obsidian Mine", "mine", new(360, 0, 220)),
        new("loc.ember.ashen_forge", "ember_scar", "المسبك الرمادي", "Ashen Forge", "forge", new(420, 0, 220)),
        new("loc.ember.ashfall_camp", "ember_scar", "مأوى الرماد", "Ashfall Camp", "camp", new(360, 0, 280)),

        new("loc.frost.blueglass_cavern", "frostveil", "كهف الزجاج الأزرق", "Blueglass Cavern", "cavern", new(500, 0, 220)),
        new("loc.frost.windward_observatory", "frostveil", "مرصد الرياح", "Windward Observatory", "observatory", new(560, 0, 220)),
        new("loc.frost.frostholm_refuge", "frostveil", "ملاذ فروستهولم", "Frostholm Refuge", "refuge", new(500, 0, 280)),

        new("loc.mire.sunken_ferry", "drowned_mire", "العبّارة الغارقة", "Sunken Ferry", "ferry", new(640, 0, 220)),
        new("loc.mire.drowned_chapel", "drowned_mire", "الكنيسة المغمورة", "Drowned Chapel", "chapel", new(700, 0, 220)),
        new("loc.mire.reedwater_landing", "drowned_mire", "نُزل ريدواتر", "Reedwater Landing", "village", new(640, 0, 280)),

        new("loc.citadel.ashen_archive", "hollow_citadel", "الأرشيف الرمادي", "Ashen Archive", "archive", new(780, 0, 220)),
        new("loc.citadel.void_vault", "hollow_citadel", "خزنة العدم", "Void Vault", "vault", new(840, 0, 220)),
        new("loc.citadel.last_vigil", "hollow_citadel", "ملاذ الحراسة الأخيرة", "Last Vigil Refuge", "refuge", new(780, 0, 280))
    ];

    public static IReadOnlyList<WorldInteriorDefinition> All => Definitions;

    public static IReadOnlyList<WorldInteriorDefinition> ForRegion(string regionId) =>
        Definitions.Where(item => item.RegionId == GameCatalog.NormalizeRegionId(regionId)).ToArray();

    public static bool TryGet(string id, out WorldInteriorDefinition definition)
    {
        definition = Definitions.FirstOrDefault(item => item.Id == id)!;
        return definition is not null;
    }

    public static bool TryGetByLocation(string locationId, out WorldInteriorDefinition definition) =>
        TryGet(locationId, out definition);
}
