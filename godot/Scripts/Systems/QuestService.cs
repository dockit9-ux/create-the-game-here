using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

public partial class QuestService : Node
{
    public static QuestService Instance { get; private set; } = null!;
    public event Action<string>? QuestUpdated;
    public event Action<string>? QuestCompleted;
    public event Action<string, string>? StoryChoiceRecorded;
    public event Action<CampaignConsequenceOutcome>? CampaignEndingUnlocked;
    public Dictionary<string, QuestProgress> ActiveQuests { get; set; } = new();
    public HashSet<string> CompletedQuests { get; set; } = new();
    /// <summary>
    /// Durable world-event history. Objectives are not lost when the player
    /// completes an event before meeting its quest giver.
    /// </summary>
    public Dictionary<string, int> SignalHistory { get; set; } = new(StringComparer.Ordinal);
    /// <summary>One irreversible, validated decision per regional story quest.</summary>
    public Dictionary<string, string> StoryChoices { get; set; } = new(StringComparer.Ordinal);

    public override void _EnterTree()
    {
        Instance = this;
        QuestSignalBus.SignalPublished += OnSignalPublished;
    }

    public override void _ExitTree()
    {
        QuestSignalBus.SignalPublished -= OnSignalPublished;
        if (Instance == this)
            Instance = null!;
    }

    private void OnSignalPublished(string signalId, int amount) =>
        AddProgressBySignal(signalId, amount);

    public bool Accept(string questId)
    {
        string id = GameCatalog.NormalizeQuestId(questId);
        if (!GameCatalog.Quests.TryGetValue(id, out QuestDefinition? definition) ||
            ActiveQuests.ContainsKey(id) || CompletedQuests.Contains(id))
            return false;
        QuestProgress progress = new()
        {
            ObjectiveProgress = definition.Objectives.ToDictionary(
                objective => objective.Id,
                objective => Math.Min(objective.RequiredCount,
                    SignalHistory.GetValueOrDefault(objective.SignalId)))
        };
        ActiveQuests[id] = progress;

        // Backfill one-shot events from world state for saves created before
        // SignalHistory was introduced. New events are always reconciled above.
        const string discoveredPrefix = "world.location_discovered.";
        foreach (QuestObjectiveDefinition objective in definition.Objectives)
        {
            if (objective.SignalId.StartsWith(discoveredPrefix, StringComparison.Ordinal))
            {
                string locationId = objective.SignalId[discoveredPrefix.Length..];
                if (WorldService.Instance.DiscoveredLocations.Contains(locationId))
                    progress.ObjectiveProgress[objective.Id] = objective.RequiredCount;
            }
            else if (objective.SignalId == "world.mechanism_activated" &&
                WorldPersistentState.Instance.ActivatedMechanismIds.Count > 0)
            {
                progress.ObjectiveProgress[objective.Id] = Math.Max(
                    progress.ObjectiveProgress.GetValueOrDefault(objective.Id), 1);
            }
            else if (objective.SignalId.StartsWith(
                "world.item_acquired.", StringComparison.Ordinal))
            {
                // Backfill only explicit item-acquired objectives from a still-owned item.
                // Region-resource objectives retain their separate provenance and are
                // never inferred from inventory possession.
                string itemId = objective.SignalId["world.item_acquired.".Length..];
                int ownedQuantity = InventoryService.Instance.Count(itemId);
                if (ownedQuantity > 0)
                {
                    progress.ObjectiveProgress[objective.Id] = Math.Max(
                        progress.ObjectiveProgress.GetValueOrDefault(objective.Id),
                        Math.Min(objective.RequiredCount, ownedQuantity));
                }
            }
            else if (objective.SignalId.StartsWith(
                "world.door_opened.", StringComparison.Ordinal))
            {
                // Legacy saves persist opened doors independently of QuestService.SignalHistory.
                string doorId = objective.SignalId["world.door_opened.".Length..];
                if (WorldPersistentState.Instance.IsDoorOpened(doorId))
                    progress.ObjectiveProgress[objective.Id] = objective.RequiredCount;
            }
        }

        progress.Completed = definition.Objectives.All(objective =>
            progress.ObjectiveProgress.GetValueOrDefault(objective.Id) >= objective.RequiredCount);
        QuestUpdated?.Invoke(id);
        if (progress.Completed)
            QuestCompleted?.Invoke(id);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    /// <summary>Records an item reward/gather in the durable world-event stream.</summary>
    public void RecordItemAcquired(string itemId, int quantity = 1)
    {
        if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
            return;
        string canonicalId = GameCatalog.NormalizeItemId(itemId);
        AddProgressBySignal("world.item_acquired." + canonicalId, quantity);
    }

    /// <summary>Records the stable ID of a door after its opening animation completes.</summary>
    public void RecordDoorOpened(string doorId)
    {
        if (string.IsNullOrWhiteSpace(doorId))
            return;
        AddProgressBySignal("world.door_opened." + doorId);
    }

    public bool TryRecordStoryChoice(
        string choiceId,
        string optionId,
        out NarrativeChoiceOption? selectedOption)
    {
        selectedOption = null;
        if (!NarrativeChoiceCatalog.TryResolveOption(
                choiceId, optionId,
                out NarrativeChoiceDefinition? definition,
                out NarrativeChoiceOption? option) ||
            definition is null || option is null ||
            !CompletedQuests.Contains(definition.UnlockQuestId) ||
            StoryChoices.ContainsKey(definition.Id))
            return false;

        if (!GameCatalog.Items.ContainsKey(option.RewardItemId) ||
            option.RewardItemQuantity <= 0 ||
            option.ExperienceReward < 0 ||
            option.CurrencyReward < 0)
            return false;

        // The choice is committed once. If a full inventory prevents the item
        // reward, its value is converted to currency rather than losing the reward.
        StoryChoices.Add(definition.Id, option.Id);
        ProgressionService.Instance.AddExperience(option.ExperienceReward);
        InventoryService.Instance.AddCurrency(option.CurrencyReward);
        if (!InventoryService.Instance.AddItem(option.RewardItemId, option.RewardItemQuantity))
            InventoryService.Instance.AddCurrency(25 * option.RewardItemQuantity);
        else
            RecordItemAcquired(option.RewardItemId, option.RewardItemQuantity);

        selectedOption = option;
        QuestUpdated?.Invoke(definition.UnlockQuestId);
        NotifyStoryChoiceRecorded(definition.Id, option.Id);
        SaveService.Instance.RequestAutosave();
        NotifyFinalBossDefeated();
        return true;
    }

    /// <summary>
    /// Publishes a validated, already committed decision to live campaign
    /// actors. The same notification is used by actual dialogue recording
    /// and deterministic runtime acceptance tests.
    /// </summary>
    public bool HasAllCompletedCampaignDecisions =>
        NarrativeChoiceCatalog.Choices.Count == 5 &&
        NarrativeChoiceCatalog.Choices.All(HasResolvedCampaignChoice);

    private bool HasResolvedCampaignChoice(NarrativeChoiceDefinition? choice)
    {
        if (choice is null ||
            string.IsNullOrWhiteSpace(choice.Id) ||
            string.IsNullOrWhiteSpace(choice.UnlockQuestId) ||
            !CompletedQuests.Contains(choice.UnlockQuestId) ||
            !StoryChoices.TryGetValue(choice.Id, out string? optionId) ||
            string.IsNullOrWhiteSpace(optionId))
            return false;

        return NarrativeChoiceCatalog.TryResolveOption(
            choice.Id, optionId, out _, out NarrativeChoiceOption? option) &&
            option is not null;
    }

    public bool NotifyStoryChoiceRecorded(string choiceId, string optionId)
    {
        if (string.IsNullOrWhiteSpace(choiceId) ||
            string.IsNullOrWhiteSpace(optionId) ||
            !StoryChoices.TryGetValue(choiceId, out string? recordedOption) ||
            !string.Equals(recordedOption, optionId, StringComparison.Ordinal) ||
            !NarrativeChoiceCatalog.TryResolveOption(
                choiceId, optionId,
                out NarrativeChoiceDefinition? definition,
                out NarrativeChoiceOption? selected) ||
            definition is null ||
            selected is null ||
            !CompletedQuests.Contains(definition.UnlockQuestId))
            return false;

        StoryChoiceRecorded?.Invoke(choiceId, optionId);
        return true;
    }

    public void NotifyFinalBossDefeated()
    {
        if (WorldService.Instance is null ||
            !GodotObject.IsInstanceValid(WorldService.Instance) ||
            !WorldService.Instance.CompletedBosses.Contains("boss.rift_sovereign") ||
            !HasAllCompletedCampaignDecisions)
            return;

        // The ending concludes the complete five-region campaign. Side-story
        // decisions and a final-boss flag cannot bypass a missing main chapter.
        if (CampaignProgressionCatalog.GetSequentialCompletedCount(
                CompletedQuests, WorldService.Instance.CompletedBosses) !=
            CampaignProgressionCatalog.Count)
            return;

        CampaignConsequenceOutcome outcome = CampaignConsequenceCatalog.Resolve(StoryChoices);
        if (!outcome.HasAllFiveDecisions || outcome.Route == CampaignEndingRoute.Unresolved)
            return;

        string routeId = CampaignConsequenceCatalog.GetRouteId(outcome);
        if (routeId == "unresolved")
            return;

        WorldService.Instance.SetPersistentFlag("campaign.route." + routeId);
        WorldService.Instance.SetPersistentFlag("campaign.ending.unlocked");
        if (!WorldService.Instance.HasPersistentFlag("campaign.ending.presented"))
            CampaignEndingUnlocked?.Invoke(outcome);
    }

    public bool AddProgress(string questId, int amount = 1)
    {
        string id = GameCatalog.NormalizeQuestId(questId);
        if (amount <= 0 || !ActiveQuests.TryGetValue(id, out QuestProgress? progress) ||
            progress.Completed || !GameCatalog.Quests.TryGetValue(id, out QuestDefinition? definition))
            return false;
        QuestObjectiveDefinition? objective = definition.Objectives
            .FirstOrDefault(item => progress.ObjectiveProgress.GetValueOrDefault(item.Id) < item.RequiredCount);
        return objective is not null && AddObjectiveProgress(id, objective.Id, amount);
    }

    public int AddProgressBySignal(string signalId, int amount = 1)
    {
        if (string.IsNullOrWhiteSpace(signalId) || amount <= 0) return 0;

        // Record the signal even when no quest is active. This lets future quest
        // acceptance reconcile kills, resources, discoveries and world actions
        // already performed during natural exploration.
        long accumulated = (long)SignalHistory.GetValueOrDefault(signalId) + amount;
        int recorded = (int)Math.Clamp(accumulated, 0L, 100_000L);
        bool historyChanged = recorded != SignalHistory.GetValueOrDefault(signalId);
        SignalHistory[signalId] = recorded;
        if (historyChanged && SaveService.Instance is not null &&
            GodotObject.IsInstanceValid(SaveService.Instance))
            SaveService.Instance.RequestAutosave();

        int changed = 0;
        foreach (string questId in ActiveQuests.Keys.ToArray())
        {
            if (!GameCatalog.Quests.TryGetValue(questId, out QuestDefinition? definition)) continue;
            foreach (QuestObjectiveDefinition objective in definition.Objectives)
                if (string.Equals(objective.SignalId, signalId, StringComparison.Ordinal) &&
                    AddObjectiveProgress(questId, objective.Id, amount))
                    changed++;
        }
        return changed;
    }

    public bool AddObjectiveProgress(string questId, string objectiveId, int amount = 1)
    {
        string id = GameCatalog.NormalizeQuestId(questId);
        if (amount <= 0 || !ActiveQuests.TryGetValue(id, out QuestProgress? progress) ||
            progress.Completed || !GameCatalog.Quests.TryGetValue(id, out QuestDefinition? definition))
            return false;
        QuestObjectiveDefinition? objective = definition.Objectives.FirstOrDefault(item => item.Id == objectiveId);
        if (objective is null) return false;
        int before = Math.Clamp(
            progress.ObjectiveProgress.GetValueOrDefault(objectiveId), 0, objective.RequiredCount);
        long accumulated = (long)before + amount;
        int after = (int)Math.Clamp(
            accumulated, 0L, Math.Max(0L, objective.RequiredCount));
        if (after == before) return false;
        progress.ObjectiveProgress[objectiveId] = after;
        progress.Completed = definition.Objectives.All(item =>
            progress.ObjectiveProgress.GetValueOrDefault(item.Id) >= item.RequiredCount);
        QuestUpdated?.Invoke(id);
        SaveService.Instance.RequestAutosave();
        if (progress.Completed)
        {
            QuestCompleted?.Invoke(id);
            // Unity's original QuestLog grants XP and currency immediately when
            // the final objective is satisfied. Keep the Godot port behaviorally
            // compatible instead of leaving a completed quest pending for a claim.
            ClaimReward(id);
        }
        return true;
    }

    public bool ClaimReward(string questId)
    {
        string id = GameCatalog.NormalizeQuestId(questId);
        if (!ActiveQuests.TryGetValue(id, out QuestProgress? progress) || !progress.Completed ||
            progress.RewardClaimed || !GameCatalog.Quests.TryGetValue(id, out QuestDefinition? definition))
            return false;
        progress.RewardClaimed = true;
        ActiveQuests.Remove(id);
        CompletedQuests.Add(id);
        ProgressionService.Instance.AddExperience(definition.ExperienceReward);
        InventoryService.Instance.AddCurrency(definition.CurrencyReward);
        QuestUpdated?.Invoke(id);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public IReadOnlyList<string> GetJournalLines(bool english)
    {
        var lines = new List<string>();

        // Main campaign chapters are shown before individual side/main quests,
        // so the player always sees the next regional goal and why its gate is
        // still closed without needing to infer it from separate NPC entries.
        lines.AddRange(CampaignChapterJournal.BuildJournalLines(this, english));
        lines.Add(english ? "QUESTS & REGIONAL ACTIVITIES" : "المهام والأنشطة الإقليمية");

        foreach ((string questId, QuestProgress progress) in ActiveQuests)
        {
            if (!GameCatalog.Quests.TryGetValue(questId, out QuestDefinition? definition)) continue;

            // Preserve the original Unity journal contract: title, full quest
            // description, then every objective with its independent progress.
            lines.Add(english ? definition.NameEn : definition.NameAr);
            lines.Add(english ? definition.DescriptionEn : definition.DescriptionAr);
            foreach (QuestObjectiveDefinition objective in definition.Objectives)
            {
                int value = progress.ObjectiveProgress.GetValueOrDefault(objective.Id);
                string description = english ? objective.DescriptionEn : objective.DescriptionAr;
                lines.Add("• " + description + " (" + value + "/" + objective.RequiredCount + ")");
            }
            if (progress.Completed)
                lines.Add(english ? "  Reward ready" : "  المكافأة جاهزة");
            lines.Add(string.Empty);
        }

        foreach (string completedQuestId in CompletedQuests.OrderBy(id => id, StringComparer.Ordinal))
        {
            if (!GameCatalog.Quests.TryGetValue(completedQuestId, out QuestDefinition? definition)) continue;
            lines.Add("✓ " + (english ? definition.NameEn : definition.NameAr) +
                " — " + (english ? "Completed" : "مكتملة"));
        }

        bool hasQuestHistory = ActiveQuests.Count > 0 ||
            CompletedQuests.Count > 0 || StoryChoices.Count > 0;
        if (!hasQuestHistory)
            lines.Add(english
                ? "No quests yet. Speak to the people of the world to accept quests."
                : "لا توجد مهام بعد. تحدث مع شخصيات العالم لقبول المهام.");

        if (StoryChoices.Count > 0)
        {
            lines.Add(english ? "Regional Decisions" : "قرارات المناطق");
            foreach ((string choiceId, string optionId) in StoryChoices.OrderBy(
                pair => pair.Key, StringComparer.Ordinal))
            {
                if (!NarrativeChoiceCatalog.TryResolveOption(
                    choiceId, optionId,
                    out NarrativeChoiceDefinition? choice,
                    out NarrativeChoiceOption? option) ||
                    choice is null || option is null)
                    continue;
                lines.Add(english
                    ? $"  {choice.NameEn}: {option.LabelEn}"
                    : $"  {choice.NameAr}: {option.LabelAr}");
            }

            CampaignConsequenceOutcome outcome = CampaignConsequenceCatalog.Resolve(StoryChoices);
            lines.Add("  " + CampaignConsequenceCatalog.GetJournalSummary(outcome, english));
        }
        return lines;
    }

    public QuestSnapshot Capture() => new()
    {
        ActiveQuests = ActiveQuests.ToDictionary(pair => pair.Key, pair => pair.Value.Clone()),
        CompletedQuests = CompletedQuests.ToArray(),
        SignalHistory = new(SignalHistory, StringComparer.Ordinal),
        StoryChoices = new(StoryChoices, StringComparer.Ordinal)
    };

    public void Restore(QuestSnapshot snapshot)
    {
        SignalHistory = (snapshot.SignalHistory ?? new())
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Key) && pair.Value > 0)
            .ToDictionary(pair => pair.Key,
                pair => Math.Clamp(pair.Value, 0, 100_000), StringComparer.Ordinal);

        CompletedQuests = (snapshot.CompletedQuests ?? [])
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(GameCatalog.NormalizeQuestId)
            .Where(GameCatalog.Quests.ContainsKey)
            .ToHashSet(StringComparer.Ordinal);

        var restoredStoryChoices = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string choiceId, string optionId) in snapshot.StoryChoices ?? new())
        {
            if (!restoredStoryChoices.ContainsKey(choiceId) &&
                NarrativeChoiceCatalog.TryResolveOption(
                    choiceId, optionId,
                    out NarrativeChoiceDefinition? choice,
                    out _) &&
                choice is not null &&
                CompletedQuests.Contains(choice.UnlockQuestId))
                restoredStoryChoices.Add(choiceId, optionId);
        }
        StoryChoices = restoredStoryChoices;

        // Unity's original QuestLog ignored duplicate active records after the
        // first valid record. Use TryAdd semantics after ID normalization so
        // legacy aliases cannot throw or create duplicate active quest instances.
        var restored = new Dictionary<string, QuestProgress>(StringComparer.Ordinal);
        foreach ((string rawId, QuestProgress? savedProgress) in snapshot.ActiveQuests ?? new())
        {
            string id = GameCatalog.NormalizeQuestId(rawId);
            if (string.IsNullOrWhiteSpace(rawId) ||
                !GameCatalog.Quests.TryGetValue(id, out QuestDefinition? definition) ||
                CompletedQuests.Contains(id) ||
                restored.ContainsKey(id))
                continue;

            var progress = new QuestProgress
            {
                ObjectiveProgress = new(StringComparer.Ordinal),
                Completed = false,
                RewardClaimed = savedProgress?.RewardClaimed ?? false
            };

            foreach (QuestObjectiveDefinition objective in definition.Objectives)
            {
                int value = Math.Clamp(
                    savedProgress?.ObjectiveProgress?.GetValueOrDefault(objective.Id) ?? 0,
                    0, Math.Max(0, objective.RequiredCount));
                progress.ObjectiveProgress[objective.Id] = value;
            }

            progress.Completed = definition.Objectives.All(objective =>
                progress.ObjectiveProgress.GetValueOrDefault(objective.Id) >= objective.RequiredCount);

            // A previously claimed active record is inconsistent. Resolve it as
            // completed so an imported/corrupt save cannot award it a second time.
            if (progress.RewardClaimed)
            {
                CompletedQuests.Add(id);
                continue;
            }

            restored.Add(id, progress);
        }

        ActiveQuests = restored;
    }

    public void RestoreLegacy(string[] completedQuestIds, Dictionary<string, Dictionary<string, int>> activeProgress)
    {
        // Legacy Unity save formats did not persist event history. Keep it empty;
        // current world state is used for one-shot location/mechanism backfill.
        SignalHistory = new(StringComparer.Ordinal);
        StoryChoices = new(StringComparer.Ordinal);
        CompletedQuests = (completedQuestIds ?? []).Select(GameCatalog.NormalizeQuestId)
            .Where(GameCatalog.Quests.ContainsKey).ToHashSet();
        ActiveQuests.Clear();
        foreach ((string rawQuestId, Dictionary<string, int> objectiveProgress) in activeProgress ?? new())
        {
            string questId = GameCatalog.NormalizeQuestId(rawQuestId);
            if (!GameCatalog.Quests.TryGetValue(questId, out QuestDefinition? definition) ||
                CompletedQuests.Contains(questId)) continue;
            var progress = new QuestProgress();
            foreach (QuestObjectiveDefinition objective in definition.Objectives)
                progress.ObjectiveProgress[objective.Id] = Math.Clamp(
                    objectiveProgress.GetValueOrDefault(objective.Id), 0, objective.RequiredCount);
            progress.Completed = definition.Objectives.All(item =>
                progress.ObjectiveProgress.GetValueOrDefault(item.Id) >= item.RequiredCount);
            ActiveQuests[questId] = progress;
        }
    }
}

public sealed class QuestProgress
{
    public Dictionary<string, int> ObjectiveProgress { get; set; } = new();
    public bool Completed { get; set; }
    public bool RewardClaimed { get; set; }
    public QuestProgress Clone() => new()
    {
        ObjectiveProgress = new(ObjectiveProgress),
        Completed = Completed,
        RewardClaimed = RewardClaimed
    };
}

public sealed class QuestSnapshot
{
    public Dictionary<string, QuestProgress>? ActiveQuests { get; set; } = new();
    public string[]? CompletedQuests { get; set; } = [];
    public Dictionary<string, int>? SignalHistory { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, string>? StoryChoices { get; set; } = new(StringComparer.Ordinal);
}
