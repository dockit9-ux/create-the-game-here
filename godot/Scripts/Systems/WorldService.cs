using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Systems;

public partial class WorldService : Node
{
    public static WorldService Instance { get; private set; } = null!;
    /// <summary>Raised when a region has been requested but is not yet committed.</summary>
    public event Action<string, Vector3, Quaternion, bool>? RegionTransitionRequested;
    /// <summary>Raised only after the destination scene has passed readiness checks and committed.</summary>
    public event Action<string>? RegionChanged;
    public event Action<string>? RegionDiscovered;
    public event Action<string>? LocationDiscovered;
    public event Action<string>? WeatherChanged;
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

    public bool SetWeather(string weatherId)
    {
        string normalized = string.IsNullOrWhiteSpace(weatherId)
            ? "clear"
            : weatherId.Trim().ToLowerInvariant();
        string[] supported =
        [
            "clear", "rain", "fog", "storm", "snow", "blizzard",
            "volcanic_ash", "rift_storm", "eclipse", "toxic_mist",
            "wind", "heat_haze"
        ];
        if (!supported.Contains(normalized, StringComparer.Ordinal))
            return false;
        if (string.Equals(CurrentWeather, normalized, StringComparison.Ordinal))
            return false;

        CurrentWeather = normalized;
        AudioManager.Instance?.SetWeather(normalized);
        WeatherChanged?.Invoke(normalized);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool HasPersistentFlag(string flagId) =>
        !string.IsNullOrWhiteSpace(flagId) &&
        PersistentFlags.GetValueOrDefault(flagId);

    public bool SetPersistentFlag(string flagId, bool value = true)
    {
        if (string.IsNullOrWhiteSpace(flagId))
            return false;

        bool previous = PersistentFlags.GetValueOrDefault(flagId);
        if (previous == value)
            return false;

        if (value)
            PersistentFlags[flagId] = true;
        else
            PersistentFlags.Remove(flagId);

        SaveService.Instance.RequestAutosave();

        if (flagId.StartsWith("campaign.ending.", StringComparison.Ordinal))
            RefreshCampaignEndingState(playStinger: value);

        return true;
    }

    /// <summary>
    /// Keeps the live regional environment and adaptive score in sync with the
    /// single saved ending. Called both for new choices and save-slot restoration.
    /// </summary>
    private void RefreshCampaignEndingState(bool playStinger = false)
    {
        if (!IsInsideTree())
            return;

        foreach (Node node in GetTree().GetNodesInGroup("world_region_builder"))
        {
            if (node is WorldBuilder builder)
                builder.RefreshCampaignEndingPresentation();
        }

        HashSet<string> savedEndingFlags = PersistentFlags
            .Where(pair => pair.Value)
            .Select(pair => pair.Key)
            .ToHashSet(StringComparer.Ordinal);
        CampaignEndingDefinition? ending = CampaignEndingCatalog.Resolve(savedEndingFlags);
        if (ending is not null)
        {
            AudioManager.Instance?.SetCampaignEndingMusic(ending.Id);
            if (playStinger)
                AudioManager.Instance?.PlayCampaignEndingStinger(ending.Id);
        }
        else if (AudioManager.Instance is not null &&
            GodotObject.IsInstanceValid(AudioManager.Instance) &&
            AudioManager.Instance.CurrentMusicState.StartsWith("ending", StringComparison.Ordinal))
        {
            AudioManager.Instance.SetMusicState("explore", 2.2f);
        }
    }

    public bool UnlockRegion(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        RegionDefinition? region = GameCatalog.Regions.FirstOrDefault(r => r.Id == id);
        if (region is null || !HasOriginalEnvironment(id) ||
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

    public bool CanEnterRegion(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        RegionDefinition? region = GameCatalog.Regions.FirstOrDefault(item => item.Id == id);
        if (region is null || !HasOriginalEnvironment(id) ||
            GameState.Instance.Level < region.UnlockLevel)
            return false;

        if (id == GameState.Instance.CurrentRegion)
            return true;

        IReadOnlyList<EchoesOfTheRift.Systems.CampaignChapterDefinition> chapters =
            CampaignChapterJournal.Chapters;
        int targetIndex = -1;
        for (int index = 0; index < chapters.Count; index++)
        {
            if (string.Equals(chapters[index].RegionId, id, StringComparison.Ordinal))
            {
                targetIndex = index;
                break;
            }
        }
        if (targetIndex < 0)
            return false;
        if (targetIndex == 0)
            return true;

        QuestService? quests = QuestService.Instance;
        if (quests is null || !GodotObject.IsInstanceValid(quests))
            return false;

        for (int index = 0; index < targetIndex; index++)
        {
            EchoesOfTheRift.Systems.CampaignChapterDefinition previous = chapters[index];
            if (!quests.CompletedQuests.Contains(previous.MainQuestId) ||
                !CompletedBosses.Contains(previous.BossId) ||
                !quests.StoryChoices.ContainsKey(previous.StoryChoiceId))
                return false;
        }
        return true;
    }

    public bool EnterRegion(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        if (!CanEnterRegion(id))
            return false;

        if (id == GameState.Instance.CurrentRegion)
            return true;

        if (RegionTransitionRequested is null)
            return false;

        Transform3D authoredSpawn = RegionSpawnTransform(id);
        RegionTransitionRequested.Invoke(
            id,
            authoredSpawn.Origin,
            authoredSpawn.Basis.GetRotationQuaternion(),
            true);
        return true;
    }

    /// <summary>
    /// Commits a destination only after WorldRegionLoader has made the authored
    /// scene ready. Failed transitions must never call this method.
    /// </summary>
    public void CommitRegionTransition(string regionId, Vector3 spawnPosition) =>
        CommitRegionTransition(regionId, spawnPosition, GameState.Instance.PlayerRotation);

    public void CommitRegionTransition(
        string regionId, Vector3 spawnPosition, Quaternion spawnRotation)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        if (!GameCatalog.Regions.Any(region => region.Id == id) ||
            !HasOriginalEnvironment(id))
            throw new InvalidOperationException($"Cannot commit unavailable region '{id}'.");

        GameState.Instance.CurrentRegion = id;
        GameState.Instance.PlayerPosition = spawnPosition;
        GameState.Instance.PlayerRotation = NormalizeRotation(spawnRotation);
        if (DiscoveredRegions.Add(id))
            RegionDiscovered?.Invoke(id);

        // Unity WorldAtmosphereController.ApplyRegion starts with the
        // region asset's DefaultWeather. Godot's atmosphere then cycles through
        // that region's additional Weather profiles after the configured interval.
        SetWeather(GameCatalog.GetRegion(id).DefaultWeatherId);

        RegionChanged?.Invoke(id);
        SaveService.Instance.RequestAutosave();
    }

    public Transform3D RegionSpawnTransform(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        foreach (Node node in GetTree().GetNodesInGroup("region_spawn_points"))
        {
            if (node is RegionSpawnPoint spawnPoint &&
                GameCatalog.NormalizeRegionId(spawnPoint.RegionId) == id)
                return spawnPoint.GlobalTransform;
        }

        // Fallback positions are preserved from Unity. Authored Godot markers
        // supply the full position and orientation whenever they are present.
        Vector3 fallback = id switch
        {
            "verdant_reach" => new Vector3(0, 1, 0),
            "ember_scar" => new Vector3(-18, .7f, 18),
            "frostveil" => new Vector3(-18, .7f, 17),
            "drowned_mire" => new Vector3(-18, .55f, 17),
            "hollow_citadel" => new Vector3(-18, .8f, 18),
            _ => Vector3.Zero
        };
        return new Transform3D(Basis.Identity, fallback);
    }

    public Vector3 RegionSpawnPosition(string regionId) =>
        RegionSpawnTransform(regionId).Origin;

    public Quaternion RegionSpawnRotation(string regionId) =>
        RegionSpawnTransform(regionId).Basis.GetRotationQuaternion();


    public bool DiscoverRegion(string regionId)
    {
        if (string.IsNullOrWhiteSpace(regionId)) return false;
        string id = GameCatalog.NormalizeRegionId(regionId);
        if (string.IsNullOrWhiteSpace(id) ||
            !GameCatalog.Regions.Any(region => region.Id == id) ||
            !DiscoveredRegions.Add(id))
            return false;

        RegionDiscovered?.Invoke(id);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool IsRegionDiscovered(string regionId)
    {
        if (string.IsNullOrWhiteSpace(regionId)) return false;
        return DiscoveredRegions.Contains(GameCatalog.NormalizeRegionId(regionId));
    }

    public void RequestMapOpen(string regionId)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        if (GameCatalog.Regions.Any(region => region.Id == id))
            MapOpenRequested?.Invoke(id);
    }

    public bool IsLocationDiscovered(string locationId) =>
        !string.IsNullOrWhiteSpace(locationId) && DiscoveredLocations.Contains(locationId);

    public bool DiscoverLocation(string locationId)
    {
        if (string.IsNullOrWhiteSpace(locationId) ||
            !GameCatalog.MapLocations.Any(location =>
                string.Equals(location.Id, locationId, StringComparison.Ordinal)) ||
            !DiscoveredLocations.Add(locationId))
            return false;

        // Unity WorldDiscoveryState has one location-discovery flag. A shrine
        // authored as a fast-travel point becomes travel-eligible as soon as its
        // discovery trigger fires; no extra hidden activation action exists.
        if (GameCatalog.MapLocations.Any(location =>
            location.Id == locationId &&
            location.Kind == MapLocationKind.Shrine &&
            location.SupportsFastTravel))
            ActivatedShrines.Add(locationId);

        LocationDiscovered?.Invoke(locationId);
        QuestSignalBus.Publish("world.location_discovered", 1);
        QuestSignalBus.Publish("world.location_discovered." + locationId, 1);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool ActivateShrine(string shrineId)
    {
        if (string.IsNullOrWhiteSpace(shrineId) ||
            !GameCatalog.MapLocations.Any(location =>
                location.Id == shrineId && location.Kind == MapLocationKind.Shrine) ||
            !ActivatedShrines.Add(shrineId)) return false;
        DiscoverLocation(shrineId);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool HasFastTravelShrineInRegion(string regionId) =>
        GameCatalog.MapLocations.Any(location =>
            location.RegionId == regionId &&
            location.Kind == MapLocationKind.Shrine &&
            ActivatedShrines.Contains(location.Id));

    public bool FastTravel(string regionId, Vector3 spawnPosition) =>
        FastTravel(regionId, spawnPosition, GameState.Instance.PlayerRotation);

    public bool FastTravel(string regionId, Vector3 spawnPosition, Quaternion spawnRotation)
    {
        string id = GameCatalog.NormalizeRegionId(regionId);
        if (!DiscoveredRegions.Contains(id) || !HasOriginalEnvironment(id) ||
            !HasFastTravelShrineInRegion(id))
            return false;

        if (RegionTransitionRequested is null)
            return false;

        RegionTransitionRequested.Invoke(id, spawnPosition, NormalizeRotation(spawnRotation), false);
        return true;
    }

    public bool FastTravel(MapLocationDefinition location)
    {
        if (location is null ||
            !location.SupportsFastTravel ||
            location.Kind != MapLocationKind.Shrine ||
            !DiscoveredLocations.Contains(location.Id) ||
            !ActivatedShrines.Contains(location.Id))
            return false;

        return FastTravel(location.RegionId, location.TravelPosition, location.SafeTravelRotation);
    }

    public static Quaternion NormalizeRotation(Quaternion rotation)
    {
        if (!float.IsFinite(rotation.X) || !float.IsFinite(rotation.Y) ||
            !float.IsFinite(rotation.Z) || !float.IsFinite(rotation.W) ||
            rotation.LengthSquared() < .0001f)
            return Quaternion.Identity;
        return rotation.Normalized();
    }

    public bool MarkBossDefeated(string bossId)
    {
        if (string.IsNullOrWhiteSpace(bossId) || !CompletedBosses.Add(bossId)) return false;
        QuestSignalBus.Publish("combat.boss_defeated");
        foreach (FormDefinition form in GameCatalog.Forms.Values)
        {
            if (form.UnlockBossId == bossId)
                GameState.Instance.UnlockForm(form.Id);
        }
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public void RecordTreasureOpened() => QuestSignalBus.Publish("world.treasure_opened");
    public void RecordMechanismActivated() => QuestSignalBus.Publish("world.mechanism_activated");
    public void RecordObjectDestroyed() => QuestSignalBus.Publish("world.object_destroyed");

    public void RecordResourceGathered(string itemId, int quantity)
    {
        string canonical = GameCatalog.NormalizeItemId(itemId);
        string bare = canonical.StartsWith("item.", StringComparison.Ordinal) ? canonical[5..] : canonical;
        QuestSignalBus.Publish("world.resource_gathered", quantity);
        QuestSignalBus.Publish("world.resource_gathered.item." + bare, quantity);
        string regionSuffix = CurrentRegion.Id switch
        {
            "ember_scar" => "ember",
            "frostveil" => "frost",
            "drowned_mire" => "mire",
            "hollow_citadel" => "citadel",
            _ => "verdant"
        };
        QuestSignalBus.Publish(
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
        DiscoveredLocations = (snapshot.DiscoveredLocations ?? [])
            .Where(id => GameCatalog.MapLocations.Any(location =>
                string.Equals(location.Id, id, StringComparison.Ordinal)))
            .ToHashSet(StringComparer.Ordinal);
        ActivatedShrines = (snapshot.ActivatedShrines ?? [])
            .Where(id => GameCatalog.MapLocations.Any(location =>
                location.Id == id &&
                location.Kind == MapLocationKind.Shrine &&
                location.SupportsFastTravel))
            .ToHashSet(StringComparer.Ordinal);
        CompletedBosses = (snapshot.CompletedBosses ?? [])
            .Where(id => GameCatalog.Bosses.Any(boss =>
                string.Equals(boss.Id, id, StringComparison.Ordinal)))
            .ToHashSet(StringComparer.Ordinal);
        PersistentFlags = new(snapshot.PersistentFlags ?? new());
        CurrentWeather = snapshot.CurrentWeather;
        WorldTimeHours = (float)(((snapshot.WorldTimeHours % 24) + 24) % 24);
        ReconcileBossTransformationUnlocks();
        RefreshCampaignEndingState();
    }

    public void RestoreLegacy(string[] regions, string[] locations, string[] completedBosses)
    {
        DiscoveredRegions = (regions ?? ["VerdantReach"])
            .Select(GameCatalog.NormalizeRegionId)
            .Where(id => GameCatalog.Regions.Any(region => region.Id == id)).ToHashSet();
        if (DiscoveredRegions.Count == 0) DiscoveredRegions.Add("verdant_reach");
        DiscoveredLocations = (locations ?? [])
            .Where(id => !string.IsNullOrWhiteSpace(id) &&
                GameCatalog.MapLocations.Any(location =>
                    string.Equals(location.Id, id, StringComparison.Ordinal)))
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
        ReconcileBossTransformationUnlocks();
    }

    private void ReconcileBossTransformationUnlocks()
    {
        // Completed boss milestones are authoritative in Unity saves too.
        // Restoring progress must grant the same forms as defeating the boss live,
        // but must not emit unlock notifications or create another save event.
        foreach (FormDefinition form in GameCatalog.Forms.Values)
            if (!string.IsNullOrWhiteSpace(form.UnlockBossId) &&
                CompletedBosses.Contains(form.UnlockBossId))
                GameState.Instance.UnlockedForms.Add(form.Id);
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
