using System;
using System.Collections.Generic;
using System.Linq;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.Systems;

public sealed record CampaignChapterDefinition(
    int Number,
    string RegionId,
    string MainQuestId,
    string BossId,
    string StoryChoiceId);

/// <summary>
/// Presents the five regional main-story arcs as one campaign. A chapter is
/// complete only after its main quest, regional boss and permanent decision
/// are all recorded. The next chapter gate uses the same boss/choice contract.
/// </summary>
public static class CampaignChapterJournal
{
    private static readonly CampaignChapterDefinition[] ChapterData =
    [
        new(1, "verdant_reach", "quest.verdant.roots_that_remember",
            "boss.verdant_guardian", "choice.verdant.root_memory"),
        new(2, "ember_scar", "quest.ember.ashen_pottery",
            "boss.ember_tyrant", "choice.ember.kiln_future"),
        new(3, "frostveil", "quest.frost.windward_records",
            "boss.frost_warden", "choice.frost.watcher_record"),
        new(4, "drowned_mire", "quest.mire.last_lantern",
            "boss.mire_oracle", "choice.mire.last_lantern"),
        new(5, "hollow_citadel", "quest.citadel.names_in_ash",
            "boss.rift_sovereign", "choice.citadel.erased_names")
    ];

    public static IReadOnlyList<CampaignChapterDefinition> Chapters =>
        Array.AsReadOnly(ChapterData);

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        if (ChapterData.Length != GameCatalog.Regions.Count ||
            ChapterData.Select(chapter => chapter.RegionId)
                .Distinct(StringComparer.Ordinal).Count() != ChapterData.Length)
            failures.Add("Every authored region must have exactly one campaign chapter.");

        for (int i = 0; i < ChapterData.Length; i++)
        {
            CampaignChapterDefinition chapter = ChapterData[i];
            RegionDefinition? region = GameCatalog.Regions.FirstOrDefault(item =>
                item.Id == chapter.RegionId);
            bool questValid = GameCatalog.Quests.TryGetValue(
                chapter.MainQuestId, out QuestDefinition? quest);
            bool bossValid = GameCatalog.Bosses.Any(boss =>
                boss.Id == chapter.BossId && boss.RegionId == chapter.RegionId);
            bool choiceValid = NarrativeChoiceCatalog.TryGet(
                chapter.StoryChoiceId, out NarrativeChoiceDefinition? choice) &&
                choice is not null &&
                choice.UnlockQuestId == chapter.MainQuestId;

            if (region is null || !questValid || !bossValid || !choiceValid)
                failures.Add($"Chapter {chapter.Number} is not linked to its region, main quest, boss and choice.");
            if (i > 0 && ChapterData[i - 1].Number + 1 != chapter.Number)
                failures.Add("Campaign chapter numbering must be continuous.");
        }

        issues = failures.ToArray();
        return issues.Length == 0;
    }

    public static IReadOnlyList<string> BuildJournalLines(
        QuestService quests,
        bool english)
    {
        var lines = new List<string>();
        if (!Validate(out string[] issues))
        {
            lines.Add(english
                ? "Campaign data is incomplete."
                : "بيانات الحملة غير مكتملة.");
            lines.AddRange(issues.Select(issue => "  " + issue));
            return lines;
        }

        WorldService world = WorldService.Instance;
        string currentRegion = GameCatalog.NormalizeRegionId(
            GameState.Instance.CurrentRegion ?? "");

        lines.Add(english ? "MAIN CAMPAIGN — FIVE REGIONS" : "الحملة الرئيسية — خمس مناطق");

        foreach (CampaignChapterDefinition chapter in ChapterData)
        {
            RegionDefinition region = GameCatalog.GetRegion(chapter.RegionId);
            QuestDefinition quest = GameCatalog.Quests[chapter.MainQuestId];
            BossDefinition boss = GameCatalog.Bosses.First(item => item.Id == chapter.BossId);
            NarrativeChoiceDefinition choice = NarrativeChoiceCatalog.Choices.First(
                item => item.Id == chapter.StoryChoiceId);

            bool questDone = quests.CompletedQuests.Contains(chapter.MainQuestId);
            bool bossDone = world.CompletedBosses.Contains(chapter.BossId);
            bool choiceDone = quests.StoryChoices.TryGetValue(
                    chapter.StoryChoiceId, out string? optionId) &&
                NarrativeChoiceCatalog.TryResolveOption(
                    chapter.StoryChoiceId, optionId, out _, out _);
            bool discovered = world.DiscoveredRegions.Contains(chapter.RegionId) ||
                chapter.Number == 1;
            bool active = discovered && currentRegion == chapter.RegionId;
            bool completed = questDone && bossDone && choiceDone;

            string state = completed
                ? (english ? "COMPLETE" : "مكتمل")
                : active
                    ? (english ? "CURRENT CHAPTER" : "الفصل الحالي")
                    : discovered
                        ? (english ? "DISCOVERED" : "مكتشف")
                        : (english ? "LOCKED" : "مغلق");
            string regionName = english ? region.NameEn : region.NameAr;
            string questName = english ? quest.NameEn : quest.NameAr;
            lines.Add($"{chapter.Number}. {regionName} — {state}");
            lines.Add("  " + (english ? "Main quest: " : "المهمة الرئيسية: ") +
                questName + " — " +
                (questDone
                    ? (english ? "complete" : "مكتملة")
                    : quests.ActiveQuests.ContainsKey(chapter.MainQuestId)
                        ? GetQuestProgress(quest, quests.ActiveQuests[chapter.MainQuestId], english)
                        : (english ? "not accepted" : "لم تُقبل بعد")));

            string bossName = english ? boss.NameEn : boss.NameAr;
            lines.Add("  " + (english ? "Regional boss: " : "زعيم المنطقة: ") +
                bossName + " — " +
                (bossDone
                    ? (english ? "defeated" : "مهزوم")
                    : (english ? "not defeated" : "لم يُهزم بعد")));

            string choiceName = english ? choice.NameEn : choice.NameAr;
            string decision = choiceDone
                ? GetRecordedChoiceLabel(choice, optionId!, english)
                : (english
                    ? "decision pending — return to " + (english ? "the regional guide" : "")
                    : "القرار لم يُسجّل — عُد إلى دليل المنطقة");
            lines.Add("  " + (english ? "Permanent decision: " : "القرار الدائم: ") +
                choiceName + " — " + decision);

            if (chapter.Number < ChapterData.Length)
            {
                CampaignChapterDefinition next = ChapterData[chapter.Number];
                bool nextOpen = world.DiscoveredRegions.Contains(next.RegionId) ||
                    (bossDone && choiceDone &&
                     RegionGateCatalog.MeetsLevelRequirement(next.RegionId, GameState.Instance.Level) &&
                     world.HasOriginalEnvironment(next.RegionId));
                lines.Add("  " + (english ? "Next region gate: " : "بوابة المنطقة التالية: ") +
                    (nextOpen
                        ? (english ? "ready" : "جاهزة")
                        : (english
                            ? "requires this boss, this decision and level " +
                                GameCatalog.GetRegion(next.RegionId).UnlockLevel
                            : "تتطلب هزيمة الزعيم وتسجيل القرار وبلوغ المستوى " +
                                GameCatalog.GetRegion(next.RegionId).UnlockLevel)));
            }
            else
            {
                bool allDecisions = quests.StoryChoices.Count == NarrativeChoiceCatalog.Choices.Count;
                lines.Add("  " + (english ? "Final convergence: " : "الخاتمة النهائية: ") +
                    (allDecisions
                        ? CampaignConsequenceCatalog.GetEndingTitle(
                            CampaignConsequenceCatalog.Resolve(quests.StoryChoices).Route, english)
                        : (english ? "four other regional memories still shape the ending" :
                            "لا تزال قرارات المناطق الخمس تشكّل النهاية")));
            }
            lines.Add(string.Empty);
        }

        return lines;
    }

    private static string GetQuestProgress(
        QuestDefinition quest,
        QuestProgress progress,
        bool english)
    {
        int done = quest.Objectives.Count(objective =>
            progress.ObjectiveProgress.GetValueOrDefault(objective.Id) >= objective.RequiredCount);
        return english
            ? $"in progress — {done}/{quest.Objectives.Count} objectives"
            : $"قيد التنفيذ — {done}/{quest.Objectives.Count} أهداف";
    }

    private static string GetRecordedChoiceLabel(
        NarrativeChoiceDefinition choice,
        string optionId,
        bool english)
    {
        if (!NarrativeChoiceCatalog.TryResolveOption(
            choice.Id, optionId, out _, out NarrativeChoiceOption? option) ||
            option is null)
            return english ? "invalid saved decision" : "قرار محفوظ غير صالح";
        return english ? option.LabelEn : option.LabelAr;
    }
}
