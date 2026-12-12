using Godot;

namespace EchoesOfTheRift.Systems;

public partial class QuestService : Node
{
    public static QuestService Instance { get; private set; } = null!;
    public event Action<string>? QuestUpdated;
    public event Action<string>? QuestCompleted;
    public Dictionary<string, QuestProgress> ActiveQuests { get; set; } = new();
    public HashSet<string> CompletedQuests { get; set; } = new();

    public override void _EnterTree() => Instance = this;

    public bool Accept(string questId)
    {
        if (!GameCatalog.Quests.ContainsKey(questId) || ActiveQuests.ContainsKey(questId) ||
            CompletedQuests.Contains(questId)) return false;
        ActiveQuests[questId] = new QuestProgress();
        QuestUpdated?.Invoke(questId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool AddProgress(string questId, int amount = 1)
    {
        if (amount <= 0 || !ActiveQuests.TryGetValue(questId, out QuestProgress? progress) ||
            progress.Completed || !GameCatalog.Quests.TryGetValue(questId, out var definition))
            return false;
        progress.Progress = Math.Min(definition.Goal, progress.Progress + amount);
        progress.Completed = progress.Progress >= definition.Goal;
        QuestUpdated?.Invoke(questId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool ClaimReward(string questId)
    {
        if (!ActiveQuests.TryGetValue(questId, out QuestProgress? progress) || !progress.Completed ||
            !GameCatalog.Quests.TryGetValue(questId, out var definition)) return false;
        ActiveQuests.Remove(questId);
        CompletedQuests.Add(questId);
        ProgressionService.Instance.AddExperience(definition.Xp);
        InventoryService.Instance.AddCurrency(definition.Currency);
        QuestCompleted?.Invoke(questId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public QuestSnapshot Capture() => new()
    {
        ActiveQuests = ActiveQuests.ToDictionary(pair => pair.Key, pair => pair.Value.Clone()),
        CompletedQuests = CompletedQuests.ToArray()
    };

    public void Restore(QuestSnapshot snapshot)
    {
        ActiveQuests = (snapshot.ActiveQuests ?? new()).Where(pair => GameCatalog.Quests.ContainsKey(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value.Clone());
        CompletedQuests = (snapshot.CompletedQuests ?? []).Where(GameCatalog.Quests.ContainsKey).ToHashSet();
        foreach (string done in CompletedQuests) ActiveQuests.Remove(done);
    }
}

public sealed class QuestProgress
{
    public int Progress { get; set; }
    public bool Completed { get; set; }
    public QuestProgress Clone() => new() { Progress = Progress, Completed = Completed };
}

public sealed class QuestSnapshot
{
    public Dictionary<string, QuestProgress>? ActiveQuests { get; set; } = new();
    public string[]? CompletedQuests { get; set; } = [];
}
