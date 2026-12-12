using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

public partial class WorldService : Node
{
    public static WorldService Instance { get; private set; } = null!;
    public event Action<string>? RegionChanged;
    public event Action<string>? LocationDiscovered;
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
        RegionDefinition? region = GameCatalog.Regions.FirstOrDefault(r => r.Id == regionId);
        if (region is null || GameState.Instance.Level < region.UnlockLevel) return false;
        bool added = DiscoveredRegions.Add(regionId);
        if (added) SaveService.Instance.RequestAutosave();
        return added;
    }

    public bool EnterRegion(string regionId)
    {
        if (!DiscoveredRegions.Contains(regionId) && !UnlockRegion(regionId)) return false;
        GameState.Instance.CurrentRegion = regionId;
        CurrentWeather = GameCatalog.GetRegion(regionId).Weather[0];
        RegionChanged?.Invoke(regionId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool DiscoverLocation(string locationId)
    {
        if (string.IsNullOrWhiteSpace(locationId) || !DiscoveredLocations.Add(locationId)) return false;
        LocationDiscovered?.Invoke(locationId);
        QuestService.Instance.AddProgress("old_cartographer");
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool ActivateShrine(string shrineId)
    {
        if (!ActivatedShrines.Add(shrineId)) return false;
        DiscoverLocation(shrineId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool FastTravel(string regionId, Vector3 spawnPosition)
    {
        if (!DiscoveredRegions.Contains(regionId)) return false;
        GameState.Instance.CurrentRegion = regionId;
        GameState.Instance.PlayerPosition = spawnPosition;
        RegionChanged?.Invoke(regionId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool MarkBossDefeated(string bossId)
    {
        if (string.IsNullOrWhiteSpace(bossId) || !CompletedBosses.Add(bossId)) return false;
        QuestService.Instance.AddProgress("rift_hunt");
        SaveService.Instance.RequestAutosave();
        return true;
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
        DiscoveredRegions = (snapshot.DiscoveredRegions ?? ["verdant_reach"]).ToHashSet();
        if (DiscoveredRegions.Count == 0) DiscoveredRegions.Add("verdant_reach");
        DiscoveredLocations = (snapshot.DiscoveredLocations ?? []).ToHashSet();
        ActivatedShrines = (snapshot.ActivatedShrines ?? []).ToHashSet();
        CompletedBosses = (snapshot.CompletedBosses ?? []).ToHashSet();
        PersistentFlags = new(snapshot.PersistentFlags ?? new());
        CurrentWeather = snapshot.CurrentWeather;
        WorldTimeHours = (float)(((snapshot.WorldTimeHours % 24) + 24) % 24);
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
