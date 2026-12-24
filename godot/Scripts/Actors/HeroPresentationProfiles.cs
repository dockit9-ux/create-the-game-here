using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Shared visual identity for each original Blender-authored hero form.
/// The art importer, cloth layer, weapon trails and transformation cinematic
/// all consume this same palette so one form cannot drift into four unrelated
/// color treatments. Texture families stay biome-specific and remain neutral
/// enough to preserve the authored albedo maps.
/// </summary>
public sealed record HeroPresentationProfile(
    string FormId,
    string SourceSuffix,
    string TextureBiome,
    Color SurfaceTint,
    Color PrimaryAccent,
    Color SecondaryAccent,
    float ArmourTintStrength,
    float EnergyAccentStrength,
    float EnergyAccentEmission,
    float TrailAccentBlend);

public static class HeroPresentationProfiles
{
    private static readonly HeroPresentationProfile[] ProfileData =
    [
        new(
            "rift_awakening", "RiftAwakening", "verdant_reach",
            new Color(.94f, 1.00f, 1.00f),
            new Color(.035f, .88f, .88f),
            new Color(.18f, .48f, 1.00f),
            .045f, .34f, .18f, .44f),
        new(
            "wildheart_ascension", "WildheartAscension", "ember_scar",
            new Color(1.00f, .94f, .86f),
            new Color(1.00f, .27f, .055f),
            new Color(1.00f, .73f, .16f),
            .062f, .38f, .20f, .48f),
        new(
            "astral_ascendant", "AstralAscendant", "frostveil",
            new Color(.88f, .94f, 1.00f),
            new Color(.22f, .58f, 1.00f),
            new Color(.76f, .42f, 1.00f),
            .058f, .40f, .22f, .50f),
        new(
            "rift_sovereign", "RiftSovereign", "hollow_citadel",
            new Color(.95f, .88f, 1.00f),
            new Color(.82f, .12f, 1.00f),
            new Color(.18f, .88f, 1.00f),
            .072f, .48f, .28f, .56f)
    ];

    private static readonly IReadOnlyDictionary<string, HeroPresentationProfile> ById =
        ProfileData.ToDictionary(profile => profile.FormId, StringComparer.Ordinal);

    public static IReadOnlyList<HeroPresentationProfile> All => ProfileData;

    public static string ResolveFormId(string? source)
    {
        string value = (source ?? "").Trim()
            .Replace("ImportedForm_", "", StringComparison.OrdinalIgnoreCase)
            .Replace("EOTR_Hero_", "", StringComparison.OrdinalIgnoreCase)
            .Replace("hero:", "", StringComparison.OrdinalIgnoreCase)
            .Replace("_", "", StringComparison.Ordinal)
            .Replace("-", "", StringComparison.Ordinal)
            .ToLowerInvariant();

        if (value.Contains("wildheart", StringComparison.Ordinal))
            return "wildheart_ascension";
        if (value.Contains("astral", StringComparison.Ordinal))
            return "astral_ascendant";
        if (value.Contains("sovereign", StringComparison.Ordinal))
            return "rift_sovereign";
        return "rift_awakening";
    }

    public static HeroPresentationProfile Get(string? formId) =>
        ById[ResolveFormId(formId)];

    /// <summary>Blend weapon-category color with the active form's signature accent.</summary>
    public static Color ResolveWeaponTrailColor(string? formId, string? weaponStyle)
    {
        string style = (weaponStyle ?? "").Trim().ToLowerInvariant();
        Color weapon = style switch
        {
            "dual_blades" => new Color(.34f, .88f, 1f, .88f),
            "greatsword" => new Color(1f, .54f, .24f, .92f),
            "spear" => new Color(.72f, .9f, 1f, .86f),
            "bow" => new Color(.4f, 1f, .66f, .78f),
            "energy_weapon" => new Color(.78f, .42f, 1f, .9f),
            _ => new Color(.52f, .9f, 1f, .86f)
        };

        HeroPresentationProfile profile = Get(formId);
        Color blended = weapon.Lerp(profile.PrimaryAccent, profile.TrailAccentBlend);
        return new Color(blended.R, blended.G, blended.B, weapon.A);
    }

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        string[] expectedBiomes =
        [
            "verdant_reach", "ember_scar", "frostveil", "hollow_citadel"
        ];

        if (ProfileData.Length != 4 ||
            ProfileData.Select(profile => profile.FormId).Distinct(StringComparer.Ordinal).Count() != 4 ||
            ProfileData.Select(profile => profile.PrimaryAccent).Distinct().Count() != 4 ||
            ProfileData.Select(profile => profile.SecondaryAccent).Distinct().Count() != 4 ||
            !expectedBiomes.All(biome => ProfileData.Any(profile => profile.TextureBiome == biome)))
            failures.Add("The four hero forms need distinct accents and their mapped biome texture families.");

        foreach (HeroPresentationProfile profile in ProfileData)
        {
            if (string.IsNullOrWhiteSpace(profile.SourceSuffix) ||
                string.IsNullOrWhiteSpace(profile.TextureBiome) ||
                !float.IsFinite(profile.ArmourTintStrength) ||
                !float.IsFinite(profile.EnergyAccentStrength) ||
                !float.IsFinite(profile.EnergyAccentEmission) ||
                !float.IsFinite(profile.TrailAccentBlend) ||
                profile.ArmourTintStrength is < 0f or > .16f ||
                profile.EnergyAccentStrength is < .1f or > .7f ||
                profile.EnergyAccentEmission is < 0f or > .5f ||
                profile.TrailAccentBlend is < .1f or > .8f)
                failures.Add("Invalid material/FX profile for " + profile.FormId);
        }

        issues = failures.Distinct(StringComparer.Ordinal).ToArray();
        return issues.Length == 0;
    }
}
