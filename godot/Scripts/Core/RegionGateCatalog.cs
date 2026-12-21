using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoesOfTheRift.Core;

/// <summary>
/// The four authored regional exits. Each portal is anchored to an existing
/// LockedArea map location and advances one region along the campaign route.
/// The fifth region contains the final gate rather than another region exit.
/// </summary>
public sealed record RegionGateDefinition(
    string SourceRegionId,
    string LocationId,
    string DestinationRegionId);

public static class RegionGateCatalog
{
    private static readonly RegionGateDefinition[] GateData =
    [
        new("verdant_reach", "loc.verdant.gate", "ember_scar"),
        new("ember_scar", "loc.ember.gate", "frostveil"),
        new("frostveil", "loc.frost.gate", "drowned_mire"),
        new("drowned_mire", "loc.mire.gate", "hollow_citadel")
    ];

    public static IReadOnlyList<RegionGateDefinition> Gates => Array.AsReadOnly(GateData);

    public static bool TryGetForRegion(
        string sourceRegionId,
        out RegionGateDefinition? definition)
    {
        string normalized = GameCatalog.NormalizeRegionId(sourceRegionId ?? "");
        definition = GateData.FirstOrDefault(gate =>
            string.Equals(gate.SourceRegionId, normalized, StringComparison.Ordinal));
        return definition is not null;
    }

    public static bool MeetsLevelRequirement(string destinationRegionId, int playerLevel)
    {
        RegionDefinition? destination = GameCatalog.Regions.FirstOrDefault(region =>
            region.Id == GameCatalog.NormalizeRegionId(destinationRegionId ?? ""));
        return destination is not null &&
            playerLevel >= destination.UnlockLevel;
    }

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        if (GateData.Length != GameCatalog.Regions.Count - 1)
            failures.Add("There must be one authored exit for each region except the final region.");

        if (GateData.Select(gate => gate.SourceRegionId)
                .Distinct(StringComparer.Ordinal).Count() != GateData.Length ||
            GateData.Select(gate => gate.LocationId)
                .Distinct(StringComparer.Ordinal).Count() != GateData.Length ||
            GateData.Select(gate => gate.DestinationRegionId)
                .Distinct(StringComparer.Ordinal).Count() != GateData.Length)
            failures.Add("Regional exits must have unique source, location and destination IDs.");

        for (int index = 0; index < GateData.Length; index++)
        {
            RegionGateDefinition gate = GateData[index];
            RegionDefinition? source = GameCatalog.Regions.FirstOrDefault(region =>
                region.Id == gate.SourceRegionId);
            RegionDefinition? destination = GameCatalog.Regions.FirstOrDefault(region =>
                region.Id == gate.DestinationRegionId);
            MapLocationDefinition? location = GameCatalog.MapLocations.FirstOrDefault(item =>
                item.Id == gate.LocationId);

            int sourceIndex = source is null
                ? -1
                : Array.FindIndex(GameCatalog.Regions.ToArray(), region => region.Id == source.Id);
            int destinationIndex = destination is null
                ? -1
                : Array.FindIndex(GameCatalog.Regions.ToArray(), region => region.Id == destination.Id);
            if (source is null || destination is null ||
                sourceIndex < 0 || destinationIndex != sourceIndex + 1)
                failures.Add($"Regional exit '{gate.LocationId}' does not advance to the next authored region.");

            if (location is null ||
                location.RegionId != gate.SourceRegionId ||
                location.Kind != MapLocationKind.LockedArea)
                failures.Add($"Regional exit '{gate.LocationId}' must use its existing LockedArea map marker.");

            if (destination is not null && index + 1 < GameCatalog.Regions.Count - 1)
            {
                RegionDefinition next = GameCatalog.Regions[index + 1];
                if (destination.Id != next.Id)
                    failures.Add($"Regional exit '{gate.LocationId}' skips the authored campaign order.");
            }
        }

        bool finalRegionHasNoExit = !GateData.Any(gate =>
            gate.SourceRegionId == GameCatalog.Regions[^1].Id);
        if (!finalRegionHasNoExit)
            failures.Add("The final region must retain the final Rift gate instead of another region exit.");

        issues = failures.ToArray();
        return issues.Length == 0;
    }
}
