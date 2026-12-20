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
    public HashSet<string> VisitedInteriorIds { get; set; } = new();
    public string ActiveInteriorId { get; private set; } = "";
    public string InteriorRegionId { get; private set; } = "";
    public Vector3 InteriorReturnPosition { get; private set; } = Vector3.Zero;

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
        ClearedEncounterIds = ClearedEncounterIds.ToArray(),
        VisitedInteriorIds = VisitedInteriorIds.ToArray(),
        ActiveInteriorId = ActiveInteriorId,
        InteriorRegionId = InteriorRegionId,
        InteriorReturnPosition = [InteriorReturnPosition.X, InteriorReturnPosition.Y, InteriorReturnPosition.Z]
    };

    public void Restore(WorldObjectSnapshot snapshot)
    {
        RestoreLegacy(
            snapshot.OpenedCacheIds ?? [], snapshot.OpenedDoorIds ?? [],
            snapshot.ActivatedMechanismIds ?? [], snapshot.DestroyedObjectIds ?? [],
            snapshot.CollectedWorldDropIds ?? [], snapshot.ClearedEncounterIds ?? []);

        VisitedInteriorIds = Clean(snapshot.VisitedInteriorIds);
        ActiveInteriorId = snapshot.ActiveInteriorId ?? "";
        InteriorRegionId = snapshot.InteriorRegionId ?? "";
        float[]? position = snapshot.InteriorReturnPosition;
        bool finiteReturnPosition = position is { Length: >= 3 } &&
            float.IsFinite(position[0]) && float.IsFinite(position[1]) && float.IsFinite(position[2]);
        InteriorReturnPosition = finiteReturnPosition
            ? new Vector3(position![0], position[1], position[2])
            : Vector3.Zero;

        // Invalid room IDs, mismatched region data or corrupt return coordinates
        // must never strand a player away from the outdoor world.
        if (!string.IsNullOrEmpty(ActiveInteriorId) &&
            (!EchoesOfTheRift.World.WorldInteriorCatalog.TryGet(ActiveInteriorId, out var definition) ||
             definition.RegionId != InteriorRegionId ||
             definition.RegionId != EchoesOfTheRift.Core.GameState.Instance.CurrentRegion ||
             !finiteReturnPosition))
        {
            ActiveInteriorId = "";
            InteriorRegionId = "";
            InteriorReturnPosition = Vector3.Zero;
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
        VisitedInteriorIds = new HashSet<string>(StringComparer.Ordinal);
        ActiveInteriorId = "";
        InteriorRegionId = "";
        InteriorReturnPosition = Vector3.Zero;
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
        InteriorRegionId = regionId;
        InteriorReturnPosition = returnPosition;
        VisitedInteriorIds.Add(interiorId);
        SaveService.Instance.RequestAutosave();
        return true;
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
    public string[]? VisitedInteriorIds { get; set; } = [];
    public string? ActiveInteriorId { get; set; } = "";
    public string? InteriorRegionId { get; set; } = "";
    public float[]? InteriorReturnPosition { get; set; } = [];
}
