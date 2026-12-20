using Godot;

namespace EchoesOfTheRift.Systems;

public partial class WorldPersistentState : Node
{
    public static WorldPersistentState Instance { get; private set; } = null!;
    public HashSet<string> OpenedCacheIds { get; set; } = new();
    public HashSet<string> OpenedDoorIds { get; set; } = new();
    public HashSet<string> ActivatedMechanismIds { get; set; } = new();
    public HashSet<string> DestroyedObjectIds { get; set; } = new();
    public HashSet<string> CollectedWorldDropIds { get; set; } = new();
    public HashSet<string> ClearedEncounterIds { get; set; } = new();

    public override void _EnterTree() => Instance = this;
    public bool IsCacheOpened(string id) => OpenedCacheIds.Contains(id);
    public bool IsDoorOpened(string id) => OpenedDoorIds.Contains(id);
    public bool IsMechanismActivated(string id) => ActivatedMechanismIds.Contains(id);
    public bool IsObjectDestroyed(string id) => DestroyedObjectIds.Contains(id);
    public bool IsWorldDropCollected(string id) => CollectedWorldDropIds.Contains(id);
    public bool IsEncounterCleared(string id) => ClearedEncounterIds.Contains(id);

    public bool MarkCacheOpened(string id) => Mark(OpenedCacheIds, id);
    public bool MarkDoorOpened(string id) => Mark(OpenedDoorIds, id);
    public bool MarkMechanismActivated(string id) => Mark(ActivatedMechanismIds, id);
    public bool MarkObjectDestroyed(string id) => Mark(DestroyedObjectIds, id);
    public bool MarkWorldDropCollected(string id) => Mark(CollectedWorldDropIds, id);
    public bool MarkEncounterCleared(string id) => Mark(ClearedEncounterIds, id);

    public WorldObjectSnapshot Capture() => new()
    {
        OpenedCacheIds = OpenedCacheIds.ToArray(),
        OpenedDoorIds = OpenedDoorIds.ToArray(),
        ActivatedMechanismIds = ActivatedMechanismIds.ToArray(),
        DestroyedObjectIds = DestroyedObjectIds.ToArray(),
        CollectedWorldDropIds = CollectedWorldDropIds.ToArray(),
        ClearedEncounterIds = ClearedEncounterIds.ToArray()
    };

    public void Restore(WorldObjectSnapshot snapshot) => RestoreLegacy(
        snapshot.OpenedCacheIds ?? [], snapshot.OpenedDoorIds ?? [],
        snapshot.ActivatedMechanismIds ?? [], snapshot.DestroyedObjectIds ?? [],
        snapshot.CollectedWorldDropIds ?? [], snapshot.ClearedEncounterIds ?? []);

    public void RestoreLegacy(string[] caches, string[] doors, string[] mechanisms,
        string[] destroyedObjects, string[] collectedDrops, string[]? clearedEncounters = null)
    {
        OpenedCacheIds = Clean(caches);
        OpenedDoorIds = Clean(doors);
        ActivatedMechanismIds = Clean(mechanisms);
        DestroyedObjectIds = Clean(destroyedObjects);
        CollectedWorldDropIds = Clean(collectedDrops);
        ClearedEncounterIds = Clean(clearedEncounters);
    }

    private static bool Mark(HashSet<string> set, string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !set.Add(id)) return false;
        SaveService.Instance.RequestAutosave();
        return true;
    }

    private static HashSet<string> Clean(string[]? values) =>
        (values ?? []).Where(value => !string.IsNullOrWhiteSpace(value)).ToHashSet();
}
public sealed class WorldObjectSnapshot
{
    public string[]? OpenedCacheIds { get; set; } = [];
    public string[]? OpenedDoorIds { get; set; } = [];
    public string[]? ActivatedMechanismIds { get; set; } = [];
    public string[]? DestroyedObjectIds { get; set; } = [];
    public string[]? CollectedWorldDropIds { get; set; } = [];
    public string[]? ClearedEncounterIds { get; set; } = [];
}
