using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

/// <summary>
/// Authored exploration encounter beats for the five original regions.
/// Each beat is a small, source-rig-only enemy squad, activated near the player
/// and remembered after completion. This is a content layer, not a replacement
/// for authored bosses, quests, or the existing region population.
/// </summary>
public sealed record RegionalEncounterDefinition(
    string Id,
    string RegionId,
    Vector3 Anchor,
    string[] EnemyArchetypes);

public static class RegionalEncounterCatalog
{
    private static readonly RegionalEncounterDefinition[] Definitions =
    [
        new("encounter.verdant.old_watch", "verdant_reach", new(-22, 0, 7),
            ["stalker", "ranger", "riftling"]),
        new("encounter.verdant.root_hollow", "verdant_reach", new(22, 0, -15),
            ["lurker", "riftling", "stalker"]),
        new("encounter.verdant.sunken_path", "verdant_reach", new(0, 0, 23),
            ["ranger", "riftling", "lurker"]),

        new("encounter.ember.ash_spine", "ember_scar", new(-22, 0, -16),
            ["brute", "riftling", "elite_guard"]),
        new("encounter.ember.glass_basin", "ember_scar", new(22, 0, 17),
            ["rift_hunter", "stalker", "brute"]),
        new("encounter.ember.iron_pass", "ember_scar", new(0, 0, -24),
            ["elite_guard", "ranger", "riftling"]),

        new("encounter.frost.white_knot", "frostveil", new(-22, 0, -17),
            ["skyrake", "wraith", "ranger"]),
        new("encounter.frost.mirror_ridge", "frostveil", new(22, 0, 17),
            ["arcanist", "skyrake", "elite_guard"]),
        new("encounter.frost.blue_silence", "frostveil", new(0, 0, -24),
            ["wraith", "ranger", "skyrake"]),

        new("encounter.mire.black_reeds", "drowned_mire", new(-22, 0, -16),
            ["lurker", "arcanist", "stalker"]),
        new("encounter.mire.sunk_bells", "drowned_mire", new(22, 0, 17),
            ["rift_hunter", "lurker", "ranger"]),
        new("encounter.mire.drowned_gate", "drowned_mire", new(0, 0, -24),
            ["arcanist", "stalker", "lurker"]),

        new("encounter.citadel.broken_court", "hollow_citadel", new(-22, 0, -16),
            ["elite_guard", "brute", "wraith"]),
        new("encounter.citadel.last_gallery", "hollow_citadel", new(22, 0, 17),
            ["rift_hunter", "arcanist", "elite_guard"]),
        new("encounter.citadel.ash_crypt", "hollow_citadel", new(0, 0, -24),
            ["brute", "lurker", "wraith"])
    ];

    public static IReadOnlyList<RegionalEncounterDefinition> All => Definitions;

    public static IReadOnlyList<RegionalEncounterDefinition> ForRegion(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        return Definitions.Where(item => item.RegionId == id).ToArray();
    }

    public static bool IsValid(out string reason, bool requireOriginalActorScenes = true)
    {
        if (Definitions.Length != 15 ||
            Definitions.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != Definitions.Length)
        {
            reason = "The encounter catalogue must contain 15 uniquely identified beats.";
            return false;
        }

        string[] requiredRegions =
            ["verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"];

        foreach (string regionId in requiredRegions)
        {
            RegionalEncounterDefinition[] regionEntries =
                Definitions.Where(item => item.RegionId == regionId).ToArray();

            if (regionEntries.Length != 3)
            {
                reason = $"Region '{regionId}' must contain exactly three exploration encounters.";
                return false;
            }

            foreach (RegionalEncounterDefinition entry in regionEntries)
            {
                if (entry.EnemyArchetypes is null || entry.EnemyArchetypes.Length != 3)
                {
                    reason = $"Encounter '{entry.Id}' must define a three-enemy squad.";
                    return false;
                }

                foreach (string archetype in entry.EnemyArchetypes)
                {
                    if (!GameCatalog.Enemies.ContainsKey(archetype))
                    {
                        reason = $"Encounter '{entry.Id}' references unknown enemy '{archetype}'.";
                        return false;
                    }

                    if (requireOriginalActorScenes && !ActorSceneCatalog.HasEnemy(archetype))
                    {
                        reason = $"Encounter '{entry.Id}' requires missing original enemy scene '{archetype}'.";
                        return false;
                    }
                }
            }
        }

        reason = "";
        return true;
    }
}
