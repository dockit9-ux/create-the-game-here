using Godot;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.Core;

public enum CampaignChapterStatus
{
    Locked,
    Current,
    Completed
}

/// <summary>
/// Story chapters are derived from the existing saved quest and boss milestones.
/// Optional hidden locations add exploration rewards, but never block the main
/// campaign. No duplicate save schema is introduced.
/// </summary>
public sealed record CampaignChapterDefinition(
    int Order,
    string Id,
    string RegionId,
    string QuestId,
    string BossId,
    string OptionalSecretLocationId,
    string TitleArabic,
    string TitleEnglish,
    string SummaryArabic,
    string SummaryEnglish,
    string SecretArabic,
    string SecretEnglish);

public static class CampaignProgressionCatalog
{
    private static readonly CampaignChapterDefinition[] Definitions =
    [
        new(
            1, "campaign.roots", "verdant_reach",
            "quest.first_echoes", "boss.verdant_guardian",
            "loc.verdant.watchtower",
            "أصداء الجذور", "Echoes of the Roots",
            "اتبع الهمسات بين أطلال الغابة، واجمع أولى الأدلة على أن الصدع يغيّر ذاكرة العالم.",
            "Follow the whispers through the forest ruins and uncover the first signs that the Rift is altering the world's memory.",
            "برج المراقبة المنهار", "Fallen Watchtower"),
        new(
            2, "campaign.forge", "ember_scar",
            "quest.ember.ashen_forge", "boss.ember_tyrant",
            "loc.ember.obsidian_mine",
            "قلب المسبك", "Heart of the Forge",
            "أعد إشعال مسبك الرماد، واكتشف لماذا يتجمع وهج الصدع في قلب ندبة الجمر.",
            "Rekindle the Ashen Forge and discover why the Rift's power is gathering beneath Ember Scar.",
            "منجم الأوبسيديان", "Obsidian Mine"),
        new(
            3, "campaign.frost", "frostveil",
            "quest.frost.blueglass_cavern", "boss.frost_warden",
            "loc.frost.windward_observatory",
            "سجلّات الريح الباردة", "Records of the North Wind",
            "اقتفِ أثر الحراس المفقودين تحت الجليد، واستعد السجلات التي تكشف أصل العاصفة.",
            "Follow the lost watchers beneath the ice and recover the records that reveal the storm's origin.",
            "مرصد الرياح", "Windward Observatory"),
        new(
            4, "campaign.lanterns", "drowned_mire",
            "quest.mire.drowned_chapel", "boss.mire_oracle",
            "loc.mire.sunken_ferry",
            "أنوار المستنقع", "Lanterns in the Mire",
            "أعد الشظايا إلى دليل العبّارة، وأعد النور إلى المعبد الذي يخفي الطريق نحو القلعة.",
            "Return the shards to the ferryman and relight the drowned chapel that conceals the way to the Citadel.",
            "عبّارة الغارقين", "Sunken Ferry"),
        new(
            5, "campaign.void", "hollow_citadel",
            "quest.citadel.void_vault", "boss.rift_sovereign",
            "loc.citadel.outer_watch",
            "ختم الفراغ الأخير", "The Final Void Seal",
            "ادخل القلعة الجوفاء، واجمع الشظية الأخيرة، ثم واجه سيّد الصدع لإتمام الختم.",
            "Enter the Hollow Citadel, claim the final shard, and face the Rift Sovereign to complete the seal.",
            "برج الحراسة الخارجي", "Outer Watch-post")
    ];

    public static IReadOnlyList<CampaignChapterDefinition> Chapters => Definitions;
    public static int Count => Definitions.Length;

    public static bool IsChapterComplete(
        int chapterIndex,
        IReadOnlySet<string> completedQuests,
        IReadOnlySet<string> defeatedBosses)
    {
        if (chapterIndex < 0 || chapterIndex >= Definitions.Length ||
            completedQuests is null || defeatedBosses is null)
            return false;

        CampaignChapterDefinition chapter = Definitions[chapterIndex];
        return completedQuests.Contains(chapter.QuestId) &&
            defeatedBosses.Contains(chapter.BossId);
    }

    /// <summary>
    /// Later chapters stay locked until every earlier chapter is complete, even
    /// if an old save contains out-of-order region progress. Once prerequisites
    /// are met, already-completed later milestones are recognized automatically.
    /// </summary>
    public static CampaignChapterStatus ResolveChapterStatus(
        int chapterIndex,
        IReadOnlySet<string> completedQuests,
        IReadOnlySet<string> defeatedBosses)
    {
        if (chapterIndex < 0 || chapterIndex >= Definitions.Length ||
            completedQuests is null || defeatedBosses is null)
            return CampaignChapterStatus.Locked;

        int firstIncomplete = -1;
        for (int index = 0; index < Definitions.Length; index++)
        {
            if (IsChapterComplete(index, completedQuests, defeatedBosses))
                continue;

            firstIncomplete = index;
            break;
        }

        if (firstIncomplete < 0 || chapterIndex < firstIncomplete)
            return CampaignChapterStatus.Completed;
        if (chapterIndex == firstIncomplete)
            return CampaignChapterStatus.Current;
        return CampaignChapterStatus.Locked;
    }

    public static CampaignChapterStatus GetStatus(int chapterIndex)
    {
        HashSet<string> completedQuests =
            QuestService.Instance?.CompletedQuests ?? new HashSet<string>();
        HashSet<string> defeatedBosses =
            WorldService.Instance?.CompletedBosses ?? new HashSet<string>();
        return ResolveChapterStatus(chapterIndex, completedQuests, defeatedBosses);
    }

    public static int GetSequentialCompletedCount(
        IReadOnlySet<string> completedQuests,
        IReadOnlySet<string> defeatedBosses)
    {
        int count = 0;
        while (count < Definitions.Length &&
            IsChapterComplete(count, completedQuests, defeatedBosses))
            count++;
        return count;
    }

    public static int GetCurrentChapterIndex()
    {
        HashSet<string> completedQuests =
            QuestService.Instance?.CompletedQuests ?? new HashSet<string>();
        HashSet<string> defeatedBosses =
            WorldService.Instance?.CompletedBosses ?? new HashSet<string>();

        for (int index = 0; index < Definitions.Length; index++)
            if (ResolveChapterStatus(index, completedQuests, defeatedBosses) ==
                CampaignChapterStatus.Current)
                return index;
        return -1;
    }

    public static IReadOnlyList<string> GetJournalLines(bool english)
    {
        var lines = new List<string>();
        HashSet<string> completedQuests =
            QuestService.Instance?.CompletedQuests ?? new HashSet<string>();
        HashSet<string> defeatedBosses =
            WorldService.Instance?.CompletedBosses ?? new HashSet<string>();

        int sequentiallyCompleted = GetSequentialCompletedCount(
            completedQuests, defeatedBosses);
        if (english)
            lines.Add($"MAIN CAMPAIGN  •  {sequentiallyCompleted}/{Definitions.Length} chapters complete");
        else
            lines.Add($"الحملة الرئيسية  •  {sequentiallyCompleted}/{Definitions.Length} فصول مكتملة");

        int currentIndex = GetCurrentChapterIndex();
        if (currentIndex < 0)
        {
            lines.Add(english
                ? "The five regional seals are restored. The main campaign is complete."
                : "أُعيدت الأختام الإقليمية الخمسة. اكتملت الحملة الرئيسية.");

            HashSet<string> persistentFlags = WorldService.Instance?.PersistentFlags
                .Where(flag => flag.Value)
                .Select(flag => flag.Key)
                .ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal);
            CampaignEndingDefinition? ending = CampaignEndingCatalog.Resolve(persistentFlags);
            if (ending is not null)
            {
                lines.Add(english
                    ? "ENDING  •  " + ending.TitleEnglish
                    : "النهاية  •  " + ending.TitleArabic);
                lines.Add(english ? ending.EpilogueEnglish : ending.EpilogueArabic);
            }
            else if (CampaignEndingCatalog.HasConflictingEndings(persistentFlags))
            {
                lines.Add(english
                    ? "Conflicting ending records were found. The final outcome needs save-data review."
                    : "وُجد تعارض بين سجلات النهايات. يحتاج المصير الأخير إلى مراجعة بيانات الحفظ.");
            }
            else
            {
                lines.Add(english
                    ? "Final choice unlocked: speak with Orin in the Hollow Citadel."
                    : "انفتح الاختيار الأخير: تحدث مع أورين في القلعة الجوفاء.");

                foreach (CampaignEndingDefinition path in CampaignEndingCatalog.All)
                {
                    int found = CampaignEndingCatalog.CountCollectedStoryEvidence(
                        path.Id, persistentFlags);
                    int total = CampaignEndingCatalog.RequiredStoryEvidence(path.Id).Count;
                    bool unlocked = CampaignEndingCatalog.HasRequiredStoryEvidence(
                        path.Id, persistentFlags);
                    lines.Add(english
                        ? $"ENDING PATH • {path.TitleEnglish} • Evidence {found}/{total} • {(unlocked ? "Available" : "Locked")}"
                        : $"مسار النهاية • {path.TitleArabic} • الأدلة {found}/{total} • {(unlocked ? "متاح" : "مقفل")}");
                }
            }
        }
        else
        {
            CampaignChapterDefinition chapter = Definitions[currentIndex];
            string title = english ? chapter.TitleEnglish : chapter.TitleArabic;
            string summary = english ? chapter.SummaryEnglish : chapter.SummaryArabic;
            lines.Add(english
                ? $"CURRENT CHAPTER  •  {chapter.Order}/{Definitions.Length}  •  {title}"
                : $"الفصل الحالي  •  {chapter.Order}/{Definitions.Length}  •  {title}");
            lines.Add(summary);

            bool questComplete = completedQuests.Contains(chapter.QuestId);
            bool questAccepted = QuestService.Instance is not null &&
                QuestService.Instance.ActiveQuests.ContainsKey(chapter.QuestId);
            string questName = GameCatalog.Quests.TryGetValue(
                chapter.QuestId, out QuestDefinition? quest)
                ? (english ? quest.NameEn : quest.NameAr)
                : chapter.QuestId;
            string questState = questComplete
                ? (english ? "Complete" : "مكتملة")
                : questAccepted
                    ? (english ? "In progress" : "قيد التنفيذ")
                    : (english ? "Not accepted" : "لم تُقبل بعد");
            lines.Add(english
                ? $"Main objective: {questName}  •  {questState}"
                : $"المهمة الرئيسية: {questName}  •  {questState}");

            BossDefinition? boss = GameCatalog.Bosses.FirstOrDefault(
                item => item.Id == chapter.BossId);
            string bossName = boss is null
                ? chapter.BossId
                : english ? boss.NameEn : boss.NameAr;
            bool bossDefeated = defeatedBosses.Contains(chapter.BossId);
            lines.Add(english
                ? $"Regional boss: {bossName}  •  {(bossDefeated ? "Defeated" : "Not defeated")}"
                : $"زعيم المنطقة: {bossName}  •  {(bossDefeated ? "هُزم" : "لم يُهزم بعد")}");

            bool secretDiscovered = WorldService.Instance is not null &&
                WorldService.Instance.IsLocationDiscovered(chapter.OptionalSecretLocationId);
            string secretName = english ? chapter.SecretEnglish : chapter.SecretArabic;
            lines.Add(english
                ? $"Optional discovery: {secretName}  •  {(secretDiscovered ? "Found" : "Unexplored")}"
                : $"اكتشاف اختياري: {secretName}  •  {(secretDiscovered ? "مكتشف" : "لم يُكتشف")}");
        }

        string nextChapters = string.Join(
            english ? "  →  " : "  ←  ",
            Definitions.Where((_, index) => index > currentIndex)
                .Select(chapter => english ? chapter.TitleEnglish : chapter.TitleArabic));
        if (currentIndex >= 0 && !string.IsNullOrWhiteSpace(nextChapters))
            lines.Add(english
                ? "Ahead: " + nextChapters
                : "الفصول التالية: " + nextChapters);

        return lines;
    }

    public static bool Validate(out string[] issues)
    {
        var failures = new List<string>();
        var chapterIds = new HashSet<string>(StringComparer.Ordinal);
        var questIds = new HashSet<string>(StringComparer.Ordinal);
        var bossIds = new HashSet<string>(StringComparer.Ordinal);

        if (Definitions.Length != 5)
            failures.Add("The main campaign must contain exactly five regional chapters.");

        for (int index = 0; index < Definitions.Length; index++)
        {
            CampaignChapterDefinition chapter = Definitions[index];
            if (chapter.Order != index + 1)
                failures.Add("Campaign chapter order is not contiguous: " + chapter.Id);
            if (string.IsNullOrWhiteSpace(chapter.Id) || !chapterIds.Add(chapter.Id))
                failures.Add("Campaign chapter IDs must be unique and non-empty.");
            if (string.IsNullOrWhiteSpace(chapter.QuestId) || !questIds.Add(chapter.QuestId))
                failures.Add("Campaign main quest IDs must be unique and non-empty.");
            if (string.IsNullOrWhiteSpace(chapter.BossId) || !bossIds.Add(chapter.BossId))
                failures.Add("Campaign boss IDs must be unique and non-empty.");

            if (!GameCatalog.Regions.Any(region => region.Id == chapter.RegionId))
                failures.Add(chapter.Id + ": unknown region " + chapter.RegionId);
            if (!GameCatalog.Quests.ContainsKey(chapter.QuestId))
                failures.Add(chapter.Id + ": missing main quest " + chapter.QuestId);

            BossDefinition? boss = GameCatalog.Bosses.FirstOrDefault(
                item => item.Id == chapter.BossId);
            if (boss is null || boss.RegionId != chapter.RegionId)
                failures.Add(chapter.Id + ": boss does not belong to the chapter region.");

            MapLocationDefinition? secret = GameCatalog.MapLocations.FirstOrDefault(
                item => item.Id == chapter.OptionalSecretLocationId);
            if (secret is null || secret.RegionId != chapter.RegionId ||
                secret.Kind is not (MapLocationKind.Secret or MapLocationKind.Cave or MapLocationKind.Dungeon))
                failures.Add(chapter.Id + ": optional discovery must be a secret, cave or dungeon in the same region.");

            if (string.IsNullOrWhiteSpace(chapter.TitleArabic) ||
                string.IsNullOrWhiteSpace(chapter.TitleEnglish) ||
                string.IsNullOrWhiteSpace(chapter.SummaryArabic) ||
                string.IsNullOrWhiteSpace(chapter.SummaryEnglish))
                failures.Add(chapter.Id + ": chapter presentation must be bilingual and complete.");
        }

        issues = failures.ToArray();
        return issues.Length == 0;
    }
}
