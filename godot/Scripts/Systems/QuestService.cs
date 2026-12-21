using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

public partial class QuestService : Node
{
    public static QuestService Instance { get; private set; } = null!;
    public event Action<string>? QuestUpdated;
    public event Action<string>? QuestCompleted;
    public Dictionary<string, QuestProgress> ActiveQuests { get; set; } = new();
    public HashSet<string> CompletedQuests { get; set; } = new();
    /// <summary>
    /// Durable world-event history. Objectives are not lost when the player
    /// completes an event before meeting its quest giver.
    /// </summary>
    public Dictionary<string, int> SignalHistory { get; set; } = new(StringComparer.Ordinal);
    /// <summary>One durable outcome per authored regional story decision.</summary>
    public Dictionary<string, string> StoryChoices { get; set; } = new(StringComparer.Ordinal);

    public override void _EnterTree() => Instance = this;

    public bool CanAccept(string questId)
    {
        string id = GameCatalog.NormalizeQuestId(questId);
        bool standardPrerequisitesMet =
            GameCatalog.Quests.ContainsKey(id) &&
            !ActiveQuests.ContainsKey(id) &&
            !CompletedQuests.Contains(id) &&
            QuestCampaignCatalog.ArePrerequisitesMet(id, CompletedQuests) &&
            NarrativeChoiceCatalog.IsFollowUpQuestUnlocked(id, StoryChoices);
        if (!standardPrerequisitesMet)
            return false;

        // Fivefold Resonance is the campaign's true convergence point.
        // Each region must have a recorded choice and its chosen aftermath
        // completed, so decisions alter the route to the finale, not only dialogue.
        return id != "quest.campaign.final_resonance" ||
            NarrativeChoiceCatalog.AreRegionalConsequencesComplete(CompletedQuests, StoryChoices);
    }

    public bool Accept(string questId)
    {
        string id = GameCatalog.NormalizeQuestId(questId);
        if (!GameCatalog.Quests.TryGetValue(id, out QuestDefinition? definition) ||
            !CanAccept(id))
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
            else if (objective.SignalId.StartsWith("world.shrine_activated.", StringComparison.Ordinal))
            {
                string regionId = objective.SignalId["world.shrine_activated.".Length..];
                MapLocationDefinition? shrine = GameCatalog.MapLocations.FirstOrDefault(location =>
                    location.RegionId == regionId && location.Kind == MapLocationKind.Shrine);
                if (shrine is not null && WorldService.Instance.ActivatedShrines.Contains(shrine.Id))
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

        // Commit the decision only after its authored prerequisite and reward
        // capacity are both confirmed. This prevents a saved choice with a
        // silently missing consequence reward.
        StoryChoices[definition.Id] = option.Id;
        ProgressionService.Instance.AddExperience(option.ExperienceReward);
        InventoryService.Instance.AddCurrency(option.CurrencyReward);
        if (!InventoryService.Instance.AddItem(option.RewardItemId, option.RewardItemQuantity))
        {
            // A full inventory must not block a permanent narrative decision.
            // Convert the item portion into currency instead of losing the reward.
            InventoryService.Instance.AddCurrency(Math.Max(1, option.CurrencyReward / 2));
        }

        selectedOption = option;
        QuestUpdated?.Invoke(definition.UnlockQuestId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool AddObjectiveProgress(string questId, string objectiveId, int amount = 1)
    {
        string id = GameCatalog.NormalizeQuestId(questId);
        if (amount <= 0 || !ActiveQuests.TryGetValue(id, out QuestProgress? progress) ||
            progress.Completed || !GameCatalog.Quests.TryGetValue(id, out QuestDefinition? definition))
            return false;
        QuestObjectiveDefinition? objective = definition.Objectives.FirstOrDefault(item => item.Id == objectiveId);
        if (objective is null) return false;
        int before = progress.ObjectiveProgress.GetValueOrDefault(objectiveId);
        int after = Math.Min(objective.RequiredCount, Math.Max(0, before + amount));
        if (after == before) return false;
        progress.ObjectiveProgress[objectiveId] = after;
        progress.Completed = definition.Objectives.All(item =>
            progress.ObjectiveProgress.GetValueOrDefault(item.Id) >= item.RequiredCount);
        QuestUpdated?.Invoke(id);
        SaveService.Instance.RequestAutosave();
        if (progress.Completed) QuestCompleted?.Invoke(id);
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
        foreach ((string questId, QuestProgress progress) in ActiveQuests)
        {
            if (!GameCatalog.Quests.TryGetValue(questId, out QuestDefinition? definition)) continue;
            lines.Add(english ? definition.NameEn : definition.NameAr);
            foreach (QuestObjectiveDefinition objective in definition.Objectives)
            {
                int value = progress.ObjectiveProgress.GetValueOrDefault(objective.Id);
                string description = english ? objective.DescriptionEn : objective.DescriptionAr;
                lines.Add($"  {description} ({value}/{objective.RequiredCount})");
            }
            if (progress.Completed) lines.Add(english ? "  Reward ready" : "  المكافأة جاهزة");
        }
        if (StoryChoices.Count > 0)
        {
            lines.Add(english ? "Regional decisions" : "قرارات المناطق");
            foreach ((string choiceId, string optionId) in StoryChoices.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (!NarrativeChoiceCatalog.TryResolveOption(choiceId, optionId,
                        out NarrativeChoiceDefinition? decision, out NarrativeChoiceOption? option) ||
                    decision is null || option is null)
                    continue;
                lines.Add(english
                    ? $"  {decision.NameEn}: {option.LabelEn}"
                    : $"  {decision.NameAr}: {option.LabelAr}");
            }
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
        ActiveQuests = (snapshot.ActiveQuests ?? new())
            .Where(pair => GameCatalog.Quests.ContainsKey(GameCatalog.NormalizeQuestId(pair.Key)))
            .ToDictionary(pair => GameCatalog.NormalizeQuestId(pair.Key), pair => pair.Value.Clone());
        CompletedQuests = (snapshot.CompletedQuests ?? [])
            .Select(GameCatalog.NormalizeQuestId).Where(GameCatalog.Quests.ContainsKey).ToHashSet();
        StoryChoices = (snapshot.StoryChoices ?? new())
            .Where(pair => NarrativeChoiceCatalog.TryResolveOption(
                    pair.Key, pair.Value,
                    out NarrativeChoiceDefinition? decision, out _) &&
                decision is not null && CompletedQuests.Contains(decision.UnlockQuestId))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        foreach (string done in CompletedQuests) ActiveQuests.Remove(done);
        foreach ((string id, QuestProgress progress) in ActiveQuests)
        {
            if (!GameCatalog.Quests.TryGetValue(id, out QuestDefinition? definition)) continue;
            foreach (QuestObjectiveDefinition objective in definition.Objectives)
                if (!progress.ObjectiveProgress.ContainsKey(objective.Id))
                    progress.ObjectiveProgress[objective.Id] = 0;
            progress.Completed = definition.Objectives.All(item =>
                progress.ObjectiveProgress.GetValueOrDefault(item.Id) >= item.RequiredCount);
        }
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
