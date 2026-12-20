using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Systems;

public partial class WorldService : Node
{
    public static WorldService Instance { get; private set; } = null!;
    /// <summary>Raised when a region has been requested but is not yet committed.</summary>
    public event Action<string, Vector3, bool>? RegionTransitionRequested;
    /// <summary>Raised only after the destination scene has passed readiness checks and committed.</summary>
    public event Action<string>? RegionChanged;
    public event Action<string>? LocationDiscovered;
    public event Action<string>? MapOpenRequested;
    public HashSet<string> DiscoveredRegions { get; set; } = ["verdant_reach"];
    public HashSet<string> DiscoveredLocations { get; set; } = new();
    public HashSet<string> ActivatedShrines { get; set; } = new();
    public HashSet<string> CompletedBosses { get; set; } = new();
    public Dictionary<string, bool> PersistentFlags { get; set; } = new();
    public string CurrentWeather { get; set; } = "clear";
    public float WorldTimeHours { get; set; } = 9;

    public override void _EnterTree() => Instance = this;
    public RegionDefinition CurrentRegion => GameCatalog.GetRegion(GameState.Instance.CurrentRegion);

    public bool UnlockRegion(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        RegionDefinition? region = GameCatalog.Regions.FirstOrDefault(r => r.Id == id);
        if (!string.IsNullOrEmpty(WorldPersistentState.Instance.ActiveInteriorId) ||
            region is null || !HasOriginalEnvironment(id) ||
            GameState.Instance.Level < region.UnlockLevel) return false;
        bool added = DiscoveredRegions.Add(id);
        if (added) SaveService.Instance.RequestAutosave();
        return added;
    }

    public bool HasOriginalEnvironment(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        return RegionSceneCatalog.HasScene(id) &&
            RegionSceneCatalog.HasOriginalAssets(id);
    }

    public bool EnterRegion(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        RegionDefinition? region = GameCatalog.Regions.FirstOrDefault(item => item.Id == id);
        if (!string.IsNullOrEmpty(WorldPersistentState.Instance.ActiveInteriorId) ||
            region is null || !HasOriginalEnvironment(id) ||
            GameState.Instance.Level < region.UnlockLevel)
            return false;

        if (id == GameState.Instance.CurrentRegion)
            return true;

        if (RegionTransitionRequested is null)
            return false;

        Vector3 requestedSpawn = RegionSpawnPosition(id);
        RegionTransitionRequested.Invoke(id, requestedSpawn, true);
        return true;
    }

    /// <summary>
    /// Commits a destination only after WorldRegionLoader has made the authored
    /// scene ready. Failed transitions must never call this method.
    /// </summary>
    public void CommitRegionTransition(string regionId, Vector3 spawnPosition)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        if (!string.IsNullOrEmpty(WorldPersistentState.Instance.ActiveInteriorId))
            throw new InvalidOperationException("Cannot transition regions while the player is inside an interior.");
        if (!GameCatalog.Regions.Any(region => region.Id == id) ||
            !HasOriginalEnvironment(id))
            throw new InvalidOperationException($"Cannot commit unavailable region '{id}'.");

        GameState.Instance.CurrentRegion = id;
        GameState.Instance.PlayerPosition = spawnPosition;
        DiscoveredRegions.Add(id);

        string[] weather = GameCatalog.GetRegion(id).Weather;
        CurrentWeather = weather.Length == 0
            ? "clear"
            : weather[(int)GD.RandRange(0, weather.Length - 1)];

        RegionChanged?.Invoke(id);
        SaveService.Instance.RequestAutosave();
    }

    public Vector3 RegionSpawnPosition(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        foreach (Node node in GetTree().GetNodesInGroup("region_spawn_points"))
        {
            if (node is RegionSpawnPoint spawnPoint &&
                GameCatalog.NormalizeRegionId(spawnPoint.RegionId) == id)
                return spawnPoint.GlobalPosition;
        }

        // Preserved fallback spawn coordinates are used only when a source-authored
        // RegionSpawnPoint is not present in the currently loaded region scene.
        return id switch
        {
            "verdant_reach" => new Vector3(0, 1, 0),
            "ember_scar" => new Vector3(-18, .7f, 18),
            "frostveil" => new Vector3(-18, .7f, 17),
            "drowned_mire" => new Vector3(-18, .55f, 17),
            "hollow_citadel" => new Vector3(-18, .8f, 18),
            _ => Vector3.Zero
        };
    }

    public bool DiscoverRegion(string regionId)
    {
        if (string.IsNullOrWhiteSpace(regionId)) return false;
        string id = GameCatalog.NormalizeRegionId(regionId);
        if (string.IsNullOrWhiteSpace(id) ||
            !GameCatalog.Regions.Any(region => region.Id == id) ||
            !DiscoveredRegions.Add(id))
            return false;

        SaveService.Instance.RequestAutosave();
        return true;
    }

    public void RequestMapOpen(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        if (GameCatalog.Regions.Any(region => region.Id == id))
            MapOpenRequested?.Invoke(id);
    }

    public bool DiscoverLocation(string locationId)
    {
        if (string.IsNullOrWhiteSpace(locationId) || !DiscoveredLocations.Add(locationId)) return false;
        LocationDiscovered?.Invoke(locationId);
        QuestService.Instance.AddProgressBySignal("world.location_discovered." + locationId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool ActivateShrine(string shrineId)
    {
        if (string.IsNullOrWhiteSpace(shrineId)) return false;
        MapLocationDefinition? shrine = GameCatalog.MapLocations.FirstOrDefault(location =>
            location.Id == shrineId && location.Kind == MapLocationKind.Shrine);
        if (shrine is null || !ActivatedShrines.Add(shrineId)) return false;

        DiscoverLocation(shrineId);
        QuestService.Instance.AddProgressBySignal("world.shrine_activated." + shrine.RegionId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool HasFastTravelShrineInRegion(string regionId) =>
        GameCatalog.MapLocations.Any(location =>
            location.RegionId == regionId &&
            location.Kind == MapLocationKind.Shrine &&
            ActivatedShrines.Contains(location.Id));

    public bool FastTravel(string regionId, Vector3 spawnPosition)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        if (!string.IsNullOrEmpty(WorldPersistentState.Instance.ActiveInteriorId) ||
            !DiscoveredRegions.Contains(id) || !HasOriginalEnvironment(id) ||
            !HasFastTravelShrineInRegion(id))
            return false;

        if (RegionTransitionRequested is null)
            return false;

        RegionTransitionRequested.Invoke(id, spawnPosition, false);
        return true;
    }

    public bool MarkBossDefeated(string bossId)
    {
        if (string.IsNullOrWhiteSpace(bossId) || !CompletedBosses.Add(bossId)) return false;
        QuestService.Instance.AddProgressBySignal("combat.boss_defeated");
        foreach (FormDefinition form in GameCatalog.Forms.Values)
        {
            if (form.UnlockBossId == bossId)
                GameState.Instance.UnlockedForms.Add(form.Id);
        }
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public void RecordTreasureOpened() => QuestService.Instance.AddProgressBySignal("world.treasure_opened");
    public void RecordMechanismActivated() => QuestService.Instance.AddProgressBySignal("world.mechanism_activated");
    public void RecordObjectDestroyed() => QuestService.Instance.AddProgressBySignal("world.object_destroyed");

    public void RecordEncounterCleared(string regionId, string encounterId)
    {
        string region = GameCatalog.NormalizeRegionId(regionId);
        if (string.IsNullOrWhiteSpace(encounterId) ||
            !GameCatalog.Regions.Any(item => item.Id == region))
            return;

        QuestService.Instance.AddProgressBySignal("world.encounter_cleared");
        QuestService.Instance.AddProgressBySignal("world.encounter_cleared.region." + region);
        QuestService.Instance.AddProgressBySignal("world.encounter_cleared.id." + encounterId);
    }

    public void RecordRegionalCrisisCompleted(string regionId, string crisisId)
    {
        string region = GameCatalog.NormalizeRegionId(regionId);
        if (!RegionalCrisisCatalog.TryGet(crisisId, out RegionalCrisisDefinition crisis) ||
            crisis.RegionId != region ||
            !GameCatalog.Regions.Any(item => item.Id == region))
            return;

        QuestService.Instance.AddProgressBySignal("world.regional_crisis.completed");
        QuestService.Instance.AddProgressBySignal("world.regional_crisis.completed.region." + region);
        QuestService.Instance.AddProgressBySignal("world.regional_crisis.completed.id." + crisisId);
        SaveService.Instance.RequestAutosave();
    }

    public void RecordResourceGathered(string itemId, int quantity)
    {
        string canonical = GameCatalog.NormalizeItemId(itemId);
        string bare = canonical.StartsWith("item.", StringComparison.Ordinal) ? canonical[5..] : canonical;
        QuestService.Instance.AddProgressBySignal("world.resource_gathered", quantity);
        QuestService.Instance.AddProgressBySignal("world.resource_gathered.item." + bare, quantity);
        string regionSuffix = CurrentRegion.Id switch
        {
            "ember_scar" => "ember",
            "frostveil" => "frost",
            "drowned_mire" => "mire",
            "hollow_citadel" => "citadel",
            _ => "verdant"
        };
        QuestService.Instance.AddProgressBySignal(
            $"world.resource_gathered.region.{regionSuffix}.item.{bare}", quantity);
    }

    public WorldSnapshot Capture() => new()
    {
        DiscoveredRegions = DiscoveredRegions.ToArray(),
        DiscoveredLocations = DiscoveredLocations.ToArray(),
        ActivatedShrines = ActivatedShrines.ToArray(),
        CompletedBosses = CompletedBosses.ToArray(),
        PersistentFlags = new(PersistentFlags),
        CurrentWeather = CurrentWeather,
        WorldTimeHours = WorldTimeHours
    };

    public void Restore(WorldSnapshot snapshot)
    {
        DiscoveredRegions = (snapshot.DiscoveredRegions ?? ["verdant_reach"])
            .Select(GameCatalog.NormalizeRegionId)
            .Where(id => GameCatalog.Regions.Any(region => region.Id == id)).ToHashSet();
        if (DiscoveredRegions.Count == 0) DiscoveredRegions.Add("verdant_reach");
        DiscoveredLocations = (snapshot.DiscoveredLocations ?? []).ToHashSet();
        ActivatedShrines = (snapshot.ActivatedShrines ?? []).ToHashSet();
        CompletedBosses = (snapshot.CompletedBosses ?? []).ToHashSet();
        PersistentFlags = new(snapshot.PersistentFlags ?? new());
        CurrentWeather = snapshot.CurrentWeather;
        WorldTimeHours = (float)(((snapshot.WorldTimeHours % 24) + 24) % 24);
    }

    public void RestoreLegacy(string[] regions, string[] locations, string[] completedBosses)
    {
        DiscoveredRegions = (regions ?? ["VerdantReach"])
            .Select(GameCatalog.NormalizeRegionId)
            .Where(id => GameCatalog.Regions.Any(region => region.Id == id)).ToHashSet();
        if (DiscoveredRegions.Count == 0) DiscoveredRegions.Add("verdant_reach");
        DiscoveredLocations = (locations ?? [])
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.Ordinal);

        // Unity v1-v8 stored shrine activation only as a discovered location.
        // Godot separates discovery from fast-travel activation, so backfill only
        // locations that the source catalogue identifies as fast-travel shrines.
        ActivatedShrines = DiscoveredLocations
            .Where(id => GameCatalog.MapLocations.Any(location =>
                location.Id == id &&
                location.Kind == MapLocationKind.Shrine &&
                location.SupportsFastTravel))
            .ToHashSet(StringComparer.Ordinal);

        CompletedBosses = (completedBosses ?? [])
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.Ordinal);
    }
}
public sealed class WorldSnapshot
{
    public string[]? DiscoveredRegions { get; set; } = ["verdant_reach"];
    public string[]? DiscoveredLocations { get; set; } = [];
    public string[]? ActivatedShrines { get; set; } = [];
    public string[]? CompletedBosses { get; set; } = [];
    public Dictionary<string, bool>? PersistentFlags { get; set; } = new();
    public string CurrentWeather { get; set; } = "clear";
    public float WorldTimeHours { get; set; } = 9;
}
