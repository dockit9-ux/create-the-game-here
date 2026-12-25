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
        const string acquiredItemPrefix = "world.item_acquired.";
        const string openedDoorPrefix = "world.door_opened.";
        const string gatheredResourcePrefix = "world.resource_gathered.region.";
        foreach (QuestObjectiveDefinition objective in definition.Objectives)
        {
            string signalId = objective.SignalId;
            int current = progress.ObjectiveProgress.GetValueOrDefault(objective.Id);
            if (signalId.StartsWith(discoveredPrefix, StringComparison.Ordinal))
            {
                string locationId = signalId[discoveredPrefix.Length..];
                if (WorldService.Instance.DiscoveredLocations.Contains(locationId))
                    progress.ObjectiveProgress[objective.Id] = objective.RequiredCount;
            }
            else if (signalId.StartsWith(acquiredItemPrefix, StringComparison.Ordinal))
            {
                string itemId = GameCatalog.NormalizeItemId(signalId[acquiredItemPrefix.Length..]);
                int held = InventoryService.Instance.Count(itemId);
                if (held > 0)
                    progress.ObjectiveProgress[objective.Id] = Math.Max(
                        current, Math.Min(objective.RequiredCount, held));
            }
            else if (signalId.StartsWith(openedDoorPrefix, StringComparison.Ordinal))
            {
                string doorId = signalId[openedDoorPrefix.Length..];
                if (WorldPersistentState.Instance.IsDoorOpened(doorId))
                    progress.ObjectiveProgress[objective.Id] = objective.RequiredCount;
            }
            else if (signalId.StartsWith(gatheredResourcePrefix, StringComparison.Ordinal))
            {
                // Older saves may have the gathered material but predate the
                // durable quest-signal journal. Reconcile only the material named
                // by this objective, never an unrelated inventory item.
                int itemMarker = signalId.LastIndexOf(".item.", StringComparison.Ordinal);
                if (itemMarker >= gatheredResourcePrefix.Length)
                {
                    string itemId = GameCatalog.NormalizeItemId(
                        "item." + signalId[(itemMarker + ".item.".Length)..]);
                    int held = InventoryService.Instance.Count(itemId);
                    if (held > 0)
                        progress.ObjectiveProgress[objective.Id] = Math.Max(
                            current, Math.Min(objective.RequiredCount, held));
                }
            }
            else if (signalId == "world.mechanism_activated" &&
                WorldPersistentState.Instance.ActivatedMechanismIds.Count > 0)
            {
                progress.ObjectiveProgress[objective.Id] = Math.Max(current, 1);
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
        return lines;
    }

    public QuestSnapshot Capture() => new()
    {
        ActiveQuests = ActiveQuests.ToDictionary(pair => pair.Key, pair => pair.Value.Clone()),
        CompletedQuests = CompletedQuests.ToArray(),
        SignalHistory = new(SignalHistory, StringComparer.Ordinal)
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
}
