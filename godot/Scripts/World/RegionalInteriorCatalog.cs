using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public sealed record RegionalInteriorDefinition(
    string Id,
    string LocationId,
    string RegionId,
    MapLocationKind Kind,
    string NameArabic,
    string NameEnglish,
    Vector3 Origin,
    Vector3 EntrySpawnPosition,
    Vector3 ExitPortalPosition,
    Vector3 ActivityPosition,
    Vector3 ExteriorEntranceOffset,
    int ChamberCount,
    int Seed);

/// <summary>
/// Maps the authored Cave, Dungeon and Secret POIs to deterministic interior
/// spaces. Player positions are ordinary world transforms, so an offline save
/// made inside an interior restores there after the same region is re-composed.
/// </summary>
public static class RegionalInteriorCatalog
{
    private static readonly IReadOnlyList<RegionalInteriorDefinition> InteriorData =
        BuildDefinitions();

    public static IReadOnlyList<RegionalInteriorDefinition> All => InteriorData;

    public static IReadOnlyList<RegionalInteriorDefinition> ForRegion(string regionId)
    {
        string normalized = GameCatalog.NormalizeRegionId(regionId ?? "");
        return InteriorData.Where(item => item.RegionId == normalized).ToArray();
    }

    public static bool TryGetForLocation(
        string locationId,
        out RegionalInteriorDefinition? definition)
    {
        definition = InteriorData.FirstOrDefault(item =>
            string.Equals(item.LocationId, locationId, StringComparison.Ordinal));
        return definition is not null;
    }

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var locations = new HashSet<string>(StringComparer.Ordinal);
        var origins = new HashSet<Vector3>();

        foreach (RegionalInteriorDefinition interior in InteriorData)
        {
            MapLocationDefinition? location = GameCatalog.MapLocations.FirstOrDefault(item =>
                item.Id == interior.LocationId && item.RegionId == interior.RegionId);

            if (!ids.Add(interior.Id) || !locations.Add(interior.LocationId))
                failures.Add("Interior IDs and location anchors must be unique: " + interior.LocationId);
            if (!origins.Add(interior.Origin))
                failures.Add("Two interiors share a world origin: " + interior.Id);
            if (location is null ||
                location.Kind is not (MapLocationKind.Cave or MapLocationKind.Dungeon or MapLocationKind.Secret))
                failures.Add("Interior must be anchored to an authored Cave, Dungeon or Secret POI: " + interior.Id);
            if (interior.ChamberCount < 2 || interior.ChamberCount > 4)
                failures.Add("Interior chamber count is outside the mobile content budget: " + interior.Id);
            if (interior.EntrySpawnPosition.Y < .8f ||
                interior.ExitPortalPosition.Y < 0f ||
                interior.ActivityPosition.Y < 0f)
                failures.Add("Interior entry, exit or activity spawn is below its playable floor: " + interior.Id);
        }

        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            if (ForRegion(region.Id).Count < 2)
                failures.Add("Region requires at least two authored enterable interiors: " + region.Id);
        }

        if (InteriorData.Count < 10)
            failures.Add("The five-region campaign needs at least ten authored interior destinations.");

        issues = failures.Distinct(StringComparer.Ordinal).ToArray();
        return issues.Length == 0;
    }

    private static IReadOnlyList<RegionalInteriorDefinition> BuildDefinitions()
    {
        MapLocationDefinition[] locations = GameCatalog.MapLocations
            .Where(location => location.Kind is
                MapLocationKind.Cave or MapLocationKind.Dungeon or MapLocationKind.Secret)
            .ToArray();

        var result = new List<RegionalInteriorDefinition>(locations.Length);
        var perRegionIndex = new Dictionary<string, int>(StringComparer.Ordinal);

        for (int index = 0; index < locations.Length; index++)
        {
            MapLocationDefinition location = locations[index];
            int regionIndex = perRegionIndex.GetValueOrDefault(location.RegionId, 0);
            perRegionIndex[location.RegionId] = regionIndex + 1;

            int chambers = location.Kind switch
            {
                MapLocationKind.Dungeon => 4,
                MapLocationKind.Cave => 3,
                _ => 2
            };

            // Interiors live in a deterministic, isolated vertical layer below
            // the outdoor biome. Each room set is loaded with its owning region,
            // never as a global singleton or as a second full world.
            int campaignRegionIndex = Array.FindIndex(
                GameCatalog.Regions.ToArray(), region => region.Id == location.RegionId);
            Vector3 origin = new(
                0f,
                -160f - Math.Max(0, campaignRegionIndex) * 260f - regionIndex * 42f,
                0f);

            result.Add(new RegionalInteriorDefinition(
                "interior." + location.Id,
                location.Id,
                location.RegionId,
                location.Kind,
                location.NameAr,
                location.NameEn,
                origin,
                new Vector3(0f, 1.15f, 1.0f),
                new Vector3(0f, 0f, 4.55f),
                new Vector3(0f, 1.15f, -(chambers - 1) * 17f),
                new Vector3(0f, 0f, 3.1f),
                chambers,
                701 + index * 97));
        }

        return result.AsReadOnly();
    }
}
