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
    public HashSet<string> CompletedRegionalCrisisIds { get; set; } = new();
    public HashSet<string> VisitedInteriorIds { get; set; } = new();
    public HashSet<string> CompletedDungeonIds { get; set; } = new();
    public bool RiftConvergenceCompleted { get; private set; }
    public Dictionary<string, int> DungeonHighestFloorReached { get; set; } = new(StringComparer.Ordinal);
    public string ActiveInteriorId { get; private set; } = "";
    public string InteriorRegionId { get; private set; } = "";
    public Vector3 InteriorReturnPosition { get; private set; } = Vector3.Zero;
    public string ActiveDungeonId { get; private set; } = "";
    public int ActiveDungeonFloor { get; private set; }

    public override void _EnterTree() => Instance = this;
    public bool IsCacheOpened(string id) => OpenedCacheIds.Contains(id);
    public bool IsDoorOpened(string id) => OpenedDoorIds.Contains(id);
    public bool IsMechanismActivated(string id) => ActivatedMechanismIds.Contains(id);
    public bool IsObjectDestroyed(string id) => DestroyedObjectIds.Contains(id);
    public bool IsWorldDropCollected(string id) => CollectedWorldDropIds.Contains(id);
    public bool IsEncounterCleared(string id) => ClearedEncounterIds.Contains(id);
    public bool IsRegionalCrisisCompleted(string id) => CompletedRegionalCrisisIds.Contains(id);
    public bool IsDungeonCompleted(string id) => CompletedDungeonIds.Contains(id);
    public bool IsRiftConvergenceCompleted => RiftConvergenceCompleted;
    public bool MarkRiftConvergenceCompleted()
    {
        if (RiftConvergenceCompleted)
            return false;
        RiftConvergenceCompleted = true;
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool MarkCacheOpened(string id) => Mark(OpenedCacheIds, id);
    public bool MarkDoorOpened(string id) => Mark(OpenedDoorIds, id);
    public bool MarkMechanismActivated(string id) => Mark(ActivatedMechanismIds, id);
    public bool MarkObjectDestroyed(string id) => Mark(DestroyedObjectIds, id);
    public bool MarkWorldDropCollected(string id) => Mark(CollectedWorldDropIds, id);
    public bool MarkEncounterCleared(string id) => Mark(ClearedEncounterIds, id);
    public bool MarkRegionalCrisisCompleted(string id) =>
        EchoesOfTheRift.World.RegionalCrisisCatalog.TryGet(id, out _) &&
        Mark(CompletedRegionalCrisisIds, id);
    public bool MarkDungeonCompleted(string id) => Mark(CompletedDungeonIds, id);

    public WorldObjectSnapshot Capture() => new()
    {
        OpenedCacheIds = OpenedCacheIds.ToArray(),
        OpenedDoorIds = OpenedDoorIds.ToArray(),
        ActivatedMechanismIds = ActivatedMechanismIds.ToArray(),
        DestroyedObjectIds = DestroyedObjectIds.ToArray(),
        CollectedWorldDropIds = CollectedWorldDropIds.ToArray(),
        ClearedEncounterIds = ClearedEncounterIds.ToArray(),
        CompletedRegionalCrisisIds = CompletedRegionalCrisisIds.ToArray(),
        VisitedInteriorIds = VisitedInteriorIds.ToArray(),
        ActiveInteriorId = ActiveInteriorId,
        InteriorRegionId = InteriorRegionId,
        InteriorReturnPosition = [InteriorReturnPosition.X, InteriorReturnPosition.Y, InteriorReturnPosition.Z],
        CompletedDungeonIds = CompletedDungeonIds.ToArray(),
        RiftConvergenceCompleted = RiftConvergenceCompleted,
        DungeonHighestFloorReached = new(DungeonHighestFloorReached, StringComparer.Ordinal),
        ActiveDungeonId = ActiveDungeonId,
        ActiveDungeonFloor = ActiveDungeonFloor
    };

    public void Restore(WorldObjectSnapshot snapshot)
    {
        RestoreLegacy(
            snapshot.OpenedCacheIds ?? [], snapshot.OpenedDoorIds ?? [],
            snapshot.ActivatedMechanismIds ?? [], snapshot.DestroyedObjectIds ?? [],
            snapshot.CollectedWorldDropIds ?? [], snapshot.ClearedEncounterIds ?? []);

        CompletedRegionalCrisisIds = (snapshot.CompletedRegionalCrisisIds ?? [])
            .Where(id => EchoesOfTheRift.World.RegionalCrisisCatalog.TryGet(id, out _))
            .ToHashSet(StringComparer.Ordinal);

        VisitedInteriorIds = Clean(snapshot.VisitedInteriorIds);
        ActiveInteriorId = snapshot.ActiveInteriorId ?? "";
        InteriorRegionId = snapshot.InteriorRegionId ?? "";
        float[]? position = snapshot.InteriorReturnPosition;
        bool finiteReturnPosition = position is { Length: >= 3 } &&
            float.IsFinite(position[0]) && float.IsFinite(position[1]) && float.IsFinite(position[2]);
        InteriorReturnPosition = finiteReturnPosition
            ? new Vector3(position![0], position[1], position[2])
            : Vector3.Zero;

        RiftConvergenceCompleted = snapshot.RiftConvergenceCompleted;

        CompletedDungeonIds = (snapshot.CompletedDungeonIds ?? [])
            .Where(id => EchoesOfTheRift.World.WorldDungeonCatalog.TryGet(id, out _))
            .ToHashSet(StringComparer.Ordinal);
        DungeonHighestFloorReached = (snapshot.DungeonHighestFloorReached ?? new())
            .Where(pair => EchoesOfTheRift.World.WorldDungeonCatalog.TryGet(pair.Key, out _))
            .ToDictionary(pair => pair.Key, pair => Math.Clamp(pair.Value, 1, 3), StringComparer.Ordinal);

        ActiveDungeonId = snapshot.ActiveDungeonId ?? "";
        ActiveDungeonFloor = snapshot.ActiveDungeonFloor;
        if (!string.IsNullOrEmpty(ActiveDungeonId) &&
            (!EchoesOfTheRift.World.WorldDungeonCatalog.TryGet(ActiveDungeonId, out var dungeon) ||
             dungeon.InteriorId != ActiveInteriorId ||
             dungeon.RegionId != InteriorRegionId ||
             dungeon.RegionId != EchoesOfTheRift.Core.GameState.Instance.CurrentRegion ||
             ActiveDungeonFloor < 1 ||
             ActiveDungeonFloor > dungeon.Floors.Count ||
             string.IsNullOrEmpty(ActiveInteriorId) ||
             !finiteReturnPosition))
        {
            ActiveDungeonId = "";
            ActiveDungeonFloor = 0;
        }
        else if (string.IsNullOrEmpty(ActiveDungeonId))
        {
            ActiveDungeonFloor = 0;
        }

        // Invalid or legacy room IDs must never strand a player away from the map.
        if (!string.IsNullOrEmpty(ActiveInteriorId) &&
            (!EchoesOfTheRift.World.WorldInteriorCatalog.TryGet(ActiveInteriorId, out var definition) ||
             definition.RegionId != InteriorRegionId ||
             definition.RegionId != EchoesOfTheRift.Core.GameState.Instance.CurrentRegion ||
             !finiteReturnPosition))
        {
            ActiveInteriorId = "";
            InteriorRegionId = "";
            InteriorReturnPosition = Vector3.Zero;
            ActiveDungeonId = "";
            ActiveDungeonFloor = 0;
        }
    }

    public void RestoreLegacy(string[] caches, string[] doors, string[] mechanisms,
        string[] destroyedObjects, string[] collectedDrops, string[]? clearedEncounters = null)
    {
        OpenedCacheIds = Clean(caches);
        OpenedDoorIds = Clean(doors);
        ActivatedMechanismIds = Clean(mechanisms);
        DestroyedObjectIds = Clean(destroyedObjects);
        CollectedWorldDropIds = Clean(collectedDrops);
        ClearedEncounterIds = Clean(clearedEncounters);
        CompletedRegionalCrisisIds = new HashSet<string>(StringComparer.Ordinal);
        VisitedInteriorIds = new HashSet<string>(StringComparer.Ordinal);
        CompletedDungeonIds = new HashSet<string>(StringComparer.Ordinal);
        RiftConvergenceCompleted = false;
        DungeonHighestFloorReached = new Dictionary<string, int>(StringComparer.Ordinal);
        ActiveInteriorId = "";
        InteriorRegionId = "";
        InteriorReturnPosition = Vector3.Zero;
        ActiveDungeonId = "";
        ActiveDungeonFloor = 0;
    }

    public bool TryEnterInterior(string interiorId, string regionId, Vector3 returnPosition)
    {
        if (!EchoesOfTheRift.World.WorldInteriorCatalog.TryGet(interiorId, out var definition) ||
            definition.RegionId != EchoesOfTheRift.Core.GameCatalog.NormalizeRegionId(regionId) ||
            definition.RegionId != EchoesOfTheRift.Core.GameState.Instance.CurrentRegion ||
            !float.IsFinite(returnPosition.X) ||
            !float.IsFinite(returnPosition.Y) ||
            !float.IsFinite(returnPosition.Z) ||
            !string.IsNullOrEmpty(ActiveInteriorId))
            return false;

        ActiveInteriorId = interiorId;
        InteriorRegionId = definition.RegionId;
        InteriorReturnPosition = returnPosition;
        VisitedInteriorIds.Add(interiorId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool BeginDungeon(string dungeonId)
    {
        if (!EchoesOfTheRift.World.WorldDungeonCatalog.TryGet(dungeonId, out var dungeon) ||
            ActiveInteriorId != dungeon.InteriorId ||
            InteriorRegionId != dungeon.RegionId ||
            (!string.IsNullOrEmpty(ActiveDungeonId) && ActiveDungeonId != dungeonId))
            return false;

        ActiveDungeonId = dungeonId;
        ActiveDungeonFloor = Math.Clamp(
            DungeonHighestFloorReached.GetValueOrDefault(dungeonId, 1), 1, dungeon.Floors.Count);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool AdvanceDungeonFloor(string dungeonId, int targetFloor)
    {
        if (!EchoesOfTheRift.World.WorldDungeonCatalog.CanAdvance(dungeonId, targetFloor) ||
            ActiveDungeonId != dungeonId ||
            targetFloor != ActiveDungeonFloor + 1)
            return false;

        ActiveDungeonFloor = targetFloor;
        DungeonHighestFloorReached[dungeonId] = Math.Max(
            DungeonHighestFloorReached.GetValueOrDefault(dungeonId, 1), targetFloor);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public void EndDungeon(string dungeonId)
    {
        if (ActiveDungeonId != dungeonId)
            return;

        ActiveDungeonId = "";
        ActiveDungeonFloor = 0;
        SaveService.Instance.RequestAutosave();
    }

    public bool TryExitInterior(string interiorId, out Vector3 returnPosition)
    {
        returnPosition = Vector3.Zero;
        if (string.IsNullOrEmpty(ActiveInteriorId) ||
            !string.Equals(ActiveInteriorId, interiorId, StringComparison.Ordinal))
            return false;

        returnPosition = InteriorReturnPosition;
        ActiveInteriorId = "";
        InteriorRegionId = "";
        InteriorReturnPosition = Vector3.Zero;
        if (!string.IsNullOrEmpty(ActiveDungeonId))
        {
            ActiveDungeonId = "";
            ActiveDungeonFloor = 0;
        }
        SaveService.Instance.RequestAutosave();
        return true;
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
    public string[]? CompletedRegionalCrisisIds { get; set; } = [];
    public string[]? VisitedInteriorIds { get; set; } = [];
    public string? ActiveInteriorId { get; set; } = "";
    public string? InteriorRegionId { get; set; } = "";
    public float[]? InteriorReturnPosition { get; set; } = [];
    public string[]? CompletedDungeonIds { get; set; } = [];
    public bool RiftConvergenceCompleted { get; set; }
    public Dictionary<string, int>? DungeonHighestFloorReached { get; set; } = new(StringComparer.Ordinal);
    public string? ActiveDungeonId { get; set; } = "";
    public int ActiveDungeonFloor { get; set; }
}
