using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoesOfTheRift.Core;

/// <summary>
/// The main campaign that links the five regions into one authored
/// progression path. Existing side quests and regional bounties remain optional.
/// </summary>
public static class QuestCampaignCatalog
{
    private static readonly IReadOnlyDictionary<string, string[]> PrerequisiteMap =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["quest.campaign.verdant_seal"] =
                ["quest.first_echoes", "quest.verdant.roots_that_remember"],
            ["quest.campaign.ember_seal"] =
                ["quest.campaign.verdant_seal", "quest.ember.ashen_forge"],
            ["quest.campaign.frost_seal"] =
                ["quest.campaign.ember_seal", "quest.frost.blueglass_cavern"],
            ["quest.campaign.mire_seal"] =
                ["quest.campaign.frost_seal", "quest.mire.drowned_chapel"],
            ["quest.campaign.citadel_seal"] =
                ["quest.campaign.mire_seal", "quest.citadel.void_vault"],
            ["quest.campaign.final_resonance"] =
                [
                    "quest.campaign.verdant_seal",
                    "quest.campaign.ember_seal",
                    "quest.campaign.frost_seal",
                    "quest.campaign.mire_seal",
                    "quest.campaign.citadel_seal",
                    "quest.citadel.names_in_ash"
                ],
            ["quest.campaign.tidebound_shore"] =
                ["quest.campaign.final_resonance"],
            ["quest.campaign.rift_convergence"] =
                ["quest.campaign.tidebound_shore"]
        };

    public static IReadOnlyList<string> ChapterQuestIds =>
        [
            "quest.campaign.verdant_seal",
            "quest.campaign.ember_seal",
            "quest.campaign.frost_seal",
            "quest.campaign.mire_seal",
            "quest.campaign.citadel_seal"
        ];

    public static IReadOnlyList<string> AllCampaignQuestIds =>
        PrerequisiteMap.Keys.ToArray();

    public static bool IsCampaignQuest(string questId) =>
        PrerequisiteMap.ContainsKey(GameCatalog.NormalizeQuestId(questId));

    public static IReadOnlyList<string> GetPrerequisites(string questId) =>
        PrerequisiteMap.TryGetValue(GameCatalog.NormalizeQuestId(questId), out string[]? ids)
            ? ids
            : Array.Empty<string>();

    public static IReadOnlyList<string> GetMissingPrerequisites(
        string questId, IReadOnlySet<string> completedQuestIds)
    {
        ArgumentNullException.ThrowIfNull(completedQuestIds);
        return GetPrerequisites(questId)
            .Where(id => !completedQuestIds.Contains(GameCatalog.NormalizeQuestId(id)))
            .ToArray();
    }

    public static bool ArePrerequisitesMet(
        string questId, IReadOnlySet<string> completedQuestIds) =>
        GetMissingPrerequisites(questId, completedQuestIds).Count == 0;

    public static bool Validate(out string reason)
    {
        foreach ((string campaignId, string[] prerequisites) in PrerequisiteMap)
        {
            if (!GameCatalog.Quests.TryGetValue(campaignId, out QuestDefinition? quest))
            {
                reason = $"Campaign quest '{campaignId}' is missing from GameCatalog.";
                return false;
            }

            if (quest.Objectives.Count < 2 ||
                quest.Objectives.Any(item => string.IsNullOrWhiteSpace(item.SignalId) ||
                    item.RequiredCount <= 0))
            {
                reason = $"Campaign quest '{campaignId}' has incomplete objective data.";
                return false;
            }

            if (prerequisites.Length == 0 ||
                prerequisites.Distinct(StringComparer.Ordinal).Count() != prerequisites.Length)
            {
                reason = $"Campaign quest '{campaignId}' has an empty or duplicated prerequisite list.";
                return false;
            }

            foreach (string prerequisite in prerequisites)
            {
                if (!GameCatalog.Quests.ContainsKey(prerequisite) || prerequisite == campaignId)
                {
                    reason = $"Campaign quest '{campaignId}' references invalid prerequisite '{prerequisite}'.";
                    return false;
                }
            }

            int npcAssignments = GameCatalog.Npcs.Count(npc =>
                npc.AdditionalQuestIds?.Contains(campaignId, StringComparer.Ordinal) == true);
            if (npcAssignments != 1)
            {
                reason = $"Campaign quest '{campaignId}' must be assigned to exactly one NPC; found {npcAssignments}.";
                return false;
            }
        }

        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        bool Visit(string id)
        {
            if (visited.Contains(id)) return true;
            if (!visiting.Add(id)) return false;
            foreach (string prerequisite in GetPrerequisites(id))
                if (PrerequisiteMap.ContainsKey(prerequisite) && !Visit(prerequisite))
                    return false;
            visiting.Remove(id);
            visited.Add(id);
            return true;
        }

        foreach (string id in PrerequisiteMap.Keys)
        {
            if (!Visit(id))
            {
                reason = "Campaign prerequisite graph contains a cycle.";
                return false;
            }
        }

        string[] requiredFinalPrerequisites =
        [
            "quest.campaign.verdant_seal",
            "quest.campaign.ember_seal",
            "quest.campaign.frost_seal",
            "quest.campaign.mire_seal",
            "quest.campaign.citadel_seal",
            "quest.citadel.names_in_ash"
        ];
        if (!GetPrerequisites("quest.campaign.final_resonance")
            .OrderBy(id => id, StringComparer.Ordinal)
            .SequenceEqual(requiredFinalPrerequisites.OrderBy(id => id, StringComparer.Ordinal)))
        {
            reason = "Final campaign chapter must require all five regional seals and the Ashen Archive story quest.";
            return false;
        }

        string[] requiredShrineSignals =
        [
            "world.shrine_activated.verdant_reach",
            "world.shrine_activated.ember_scar",
            "world.shrine_activated.frostveil",
            "world.shrine_activated.drowned_mire",
            "world.shrine_activated.hollow_citadel"
        ];
        QuestDefinition finalQuest = GameCatalog.Quests["quest.campaign.final_resonance"];
        if (finalQuest.Objectives.Count != requiredShrineSignals.Length ||
            !finalQuest.Objectives.Select(item => item.SignalId)
                .OrderBy(id => id, StringComparer.Ordinal)
                .SequenceEqual(requiredShrineSignals.OrderBy(id => id, StringComparer.Ordinal)))
        {
            reason = "Final campaign chapter must require the five region-specific shrine activations.";
            return false;
        }

        QuestDefinition shoreQuest = GameCatalog.Quests["quest.campaign.tidebound_shore"];
        if (GetPrerequisites("quest.campaign.tidebound_shore").Count != 1 ||
            GetPrerequisites("quest.campaign.tidebound_shore")[0] != "quest.campaign.final_resonance" ||
            shoreQuest.Objectives.Count != 3 ||
            !shoreQuest.Objectives.Any(item =>
                item.SignalId == "world.location_discovered.loc.mire.last_shore") ||
            !shoreQuest.Objectives.Any(item =>
                item.SignalId == "world.mire.tide_beacon_activated" && item.RequiredCount == 3) ||
            !shoreQuest.Objectives.Any(item => item.SignalId == "world.mire.last_shore_cleared") ||
            !GameCatalog.NpcById["npc.mire.salim"].AdditionalQuestIds!
                .Contains("quest.campaign.tidebound_shore", StringComparer.Ordinal))
        {
            reason = "The Last Shore chapter must follow Fivefold Resonance, require three tide beacons and coast defence, and be assigned to Salim.";
            return false;
        }

        QuestDefinition convergenceQuest = GameCatalog.Quests["quest.campaign.rift_convergence"];
        if (GetPrerequisites("quest.campaign.rift_convergence").Count != 1 ||
            GetPrerequisites("quest.campaign.rift_convergence")[0] != "quest.campaign.tidebound_shore" ||
            convergenceQuest.Objectives.Count != 2 ||
            !convergenceQuest.Objectives.Any(item => item.SignalId == "world.rift_convergence.started") ||
            !convergenceQuest.Objectives.Any(item => item.SignalId == "world.rift_convergence.completed") ||
            !GameCatalog.NpcById["npc.citadel.orin"].AdditionalQuestIds!
                .Contains("quest.campaign.rift_convergence", StringComparer.Ordinal))
        {
            reason = "The true ending must follow the Last Shore chapter and be assigned to Orin.";
            return false;
        }

        reason = "";
        return true;
    }
}
