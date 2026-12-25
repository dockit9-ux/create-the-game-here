using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public sealed record RegionalLightingProfile(
    string RegionId,
    Color DaySunColor,
    Color TwilightSunColor,
    Color NightAmbientColor,
    float SunEnergyMultiplier);

public static class RegionalLightingCatalog
{
    private static readonly RegionalLightingProfile[] ProfileData =
    [
        new("verdant_reach", new Color(1f,.91f,.78f), new Color(1f,.57f,.38f), new Color(.10f,.16f,.22f), 1f),
        new("ember_scar", new Color(1f,.74f,.53f), new Color(1f,.39f,.22f), new Color(.18f,.09f,.08f), .96f),
        new("frostveil", new Color(.82f,.91f,1f), new Color(.65f,.60f,.93f), new Color(.08f,.13f,.23f), 1.04f),
        new("drowned_mire", new Color(.82f,.94f,.88f), new Color(.53f,.75f,.70f), new Color(.06f,.16f,.17f), .90f),
        new("hollow_citadel", new Color(.92f,.86f,1f), new Color(.82f,.48f,.76f), new Color(.13f,.09f,.21f), .98f)
    ];

    private static readonly IReadOnlyDictionary<string, RegionalLightingProfile> ByRegion =
        ProfileData.ToDictionary(profile => profile.RegionId, StringComparer.Ordinal);

    public static IReadOnlyList<RegionalLightingProfile> All => ProfileData;

    public static RegionalLightingProfile Get(string regionId) =>
        ByRegion.TryGetValue(GameCatalog.NormalizeRegionId(regionId), out RegionalLightingProfile? profile)
            ? profile
            : ProfileData[0];

    public static Color ResolveSunColor(string regionId, float daylight, float twilight)
    {
        RegionalLightingProfile profile = Get(regionId);
        float day = Math.Clamp(float.IsFinite(daylight) ? daylight : 0f, 0f, 1f);
        float dusk = Math.Clamp(float.IsFinite(twilight) ? twilight : 0f, 0f, 1f);
        Color dayOrDusk = profile.DaySunColor.Lerp(profile.TwilightSunColor, dusk);
        return profile.NightAmbientColor.Lightened(.46f).Lerp(dayOrDusk, day);
    }

    public static float GetWeatherSunVisibility(string weatherId) =>
        (weatherId ?? "").Trim().ToLowerInvariant() switch
        {
            "clear" => 1.00f,
            "wind" => .94f,
            "heat_haze" => .82f,
            "rain" => .72f,
            "snow" => .76f,
            "blizzard" => .48f,
            "fog" => .56f,
            "toxic_mist" => .42f,
            "volcanic_ash" => .36f,
            "rift_storm" => .30f,
            "eclipse" => .16f,
            _ => .88f
        };

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        var expected = GameCatalog.Regions
            .Select(region => GameCatalog.NormalizeRegionId(region.Id))
            .ToHashSet(StringComparer.Ordinal);
        if (expected.Count != 5 || !expected.SetEquals(ByRegion.Keys) ||
            ProfileData.Length != 5 || ByRegion.Count != ProfileData.Length)
            failures.Add("Each active region must have exactly one lighting profile.");

        foreach (RegionalLightingProfile profile in ProfileData)
        {
            if (!IsFinite(profile.DaySunColor) ||
                !IsFinite(profile.TwilightSunColor) ||
                !IsFinite(profile.NightAmbientColor) ||
                !float.IsFinite(profile.SunEnergyMultiplier) ||
                profile.SunEnergyMultiplier is < .75f or > 1.2f)
                failures.Add("Invalid dynamic lighting values for " + profile.RegionId);
        }

        issues = failures.Distinct(StringComparer.Ordinal).ToArray();
        return issues.Length == 0;
    }

    private static bool IsFinite(Color color) =>
        float.IsFinite(color.R) && float.IsFinite(color.G) &&
        float.IsFinite(color.B) && float.IsFinite(color.A);
}
