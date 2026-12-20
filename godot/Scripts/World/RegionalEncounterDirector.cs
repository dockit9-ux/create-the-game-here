using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Adds authored, proximity-activated combat beats to otherwise quiet exploration
/// spaces. It streams only one three-enemy squad at a time, uses the original
/// Blender-derived actor scenes, and persists completed encounters in the save.
/// </summary>
public partial class RegionalEncounterDirector : Node
{
    private const double PollIntervalSeconds = .5;
    private const float ActivationRadius = 22f;
    private const int MaxConcurrentEncounterActors = 3;

    private static readonly Vector3[] SquadOffsets =
    [
        new(-2.2f, 0, 0),
        new(0, 0, 2.4f),
        new(2.2f, 0, 0)
    ];

    private sealed class ActiveEncounter
    {
        public required string Id { get; init; }
        public required List<EnemyCharacter> Enemies { get; init; }
    }

    private string _configuredRegionId = "";
    private string _regionId = "";
    private Node3D? _regionRoot;
    private PackedScene? _enemyTemplate;
    private PackedScene? _bossTemplate;
    private readonly List<ActiveEncounter> _activeEncounters = [];
    private readonly HashSet<string> _failedEncounterIds = new(StringComparer.Ordinal);
    private double _pollClock;
    private bool _configurationValid;

    public string RegionId => _regionId;
    public int ActiveEncounterCount => _activeEncounters.Count;
    public int ActiveEncounterActorCount => _activeEncounters.Sum(item => item.Enemies.Count);

    public void ConfigureRegion(string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException("Encounter director must be configured before entering the scene tree.");

        _configuredRegionId = GameCatalog.NormalizeRegionId(regionId);
    }

    public override void _Ready()
    {
        _regionRoot = GetParent() as Node3D;
        _regionId = GameCatalog.NormalizeRegionId(_configuredRegionId);

        if (_regionRoot is not WorldBuilder ||
            !GameCatalog.Regions.Any(item => item.Id == _regionId))
        {
            GD.PushError("[EOTR][ENCOUNTERS] Director must be attached to its configured WorldBuilder.");
            return;
        }

        if (!RegionalEncounterCatalog.IsValid(out string validationFailure))
        {
            GD.PushError("[EOTR][ENCOUNTERS] Encounter content rejected: " + validationFailure);
            return;
        }

        _enemyTemplate = GD.Load<PackedScene>("res://scenes/actors/enemy.tscn");
        _bossTemplate = GD.Load<PackedScene>("res://scenes/actors/boss.tscn");
        if (_enemyTemplate is null || _bossTemplate is null)
        {
            GD.PushError("[EOTR][ENCOUNTERS] Original enemy or boss gameplay scene is unavailable.");
            return;
        }

        _configurationValid = true;
        SetProcess(true);
        GD.Print($"[EOTR][ENCOUNTERS] {_regionId}: " +
            $"{RegionalEncounterCatalog.ForRegion(_regionId).Count} exploration squads registered.");
    }

    public override void _Process(double delta)
    {
        if (!_configurationValid || _regionRoot is null ||
            !GodotObject.IsInstanceValid(_regionRoot) ||
            !IsCommittedRegion())
            return;

        _pollClock += delta;
        if (_pollClock < PollIntervalSeconds)
            return;
        _pollClock = 0;

        PlayerCharacter? player = PlayerTargetResolver.Resolve(GetTree());
        if (player is null || !GodotObject.IsInstanceValid(player) ||
            !player.IsInsideTree() || !player.Visible ||
            GameState.Instance.Health <= 0)
            return;

        ResolveCompletedEncounters();

        if (_activeEncounters.Count >= 1 ||
            ActiveEncounterActorCount >= MaxConcurrentEncounterActors)
            return;

        string activeDungeonId = WorldPersistentState.Instance.ActiveDungeonId;
        RegionalEncounterDefinition? next = null;
        bool dungeonEncounter = !string.IsNullOrWhiteSpace(activeDungeonId);

        if (dungeonEncounter &&
            WorldDungeonCatalog.TryGet(activeDungeonId, out WorldDungeonDefinition dungeon) &&
            WorldDungeonCatalog.TryGetFloor(activeDungeonId,
                WorldPersistentState.Instance.ActiveDungeonFloor, out WorldDungeonFloorDefinition floor))
        {
            string encounterId = floor.EncounterId(dungeon.Id);
            bool bossArenaUnlocked = string.IsNullOrWhiteSpace(floor.BossId) ||
                WorldDungeonCatalog.AreFloorSealsActivated(dungeon.Id, floor.Index);
            if (bossArenaUnlocked &&
                !WorldPersistentState.Instance.IsEncounterCleared(encounterId) &&
                !_failedEncounterIds.Contains(encounterId) &&
                IsNear(player.GlobalPosition, floor.EncounterAnchor, ActivationRadius))
            {
                next = new RegionalEncounterDefinition(
                    encounterId, dungeon.RegionId, floor.EncounterAnchor, floor.EnemyArchetypes);
            }
        }
        else if (!dungeonEncounter)
        {
            next = RegionalEncounterCatalog.ForRegion(_regionId)
                .FirstOrDefault(entry =>
                    !WorldPersistentState.Instance.IsEncounterCleared(entry.Id) &&
                    !_failedEncounterIds.Contains(entry.Id) &&
                    IsNear(player.GlobalPosition, entry.Anchor, ActivationRadius));
        }

        if (next is not null)
            SpawnEncounter(next, dungeonEncounter);
    }

    private bool IsCommittedRegion() =>
        GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id) == _regionId &&
        GameCatalog.NormalizeRegionId(GameState.Instance.CurrentRegion) == _regionId;

    private static bool IsNear(Vector3 playerPosition, Vector3 anchor, float radius)
    {
        Vector2 player = new(playerPosition.X, playerPosition.Z);
        Vector2 center = new(anchor.X, anchor.Z);
        return player.DistanceSquaredTo(center) <= radius * radius;
    }

    private void SpawnEncounter(RegionalEncounterDefinition definition, bool useAuthoredFloorHeight = false)
    {
        if (_regionRoot is null || _enemyTemplate is null || _bossTemplate is null)
            return;

        bool hasDungeonBoss = WorldDungeonCatalog.TryGetByEncounter(
            definition.Id, out WorldDungeonDefinition dungeon, out WorldDungeonFloorDefinition dungeonFloor) &&
            !string.IsNullOrWhiteSpace(dungeonFloor.BossId);
        var spawned = new List<EnemyCharacter>(MaxConcurrentEncounterActors);

        if (hasDungeonBoss)
        {
            if (!ActorSceneCatalog.HasBoss(dungeonFloor.BossId))
            {
                RejectSpawn(definition.Id, spawned,
                    $"Required original dungeon boss scene is missing for '{dungeonFloor.BossId}'.");
                return;
            }

            BossCharacter? dungeonBoss = _bossTemplate.Instantiate<BossCharacter>();
            if (dungeonBoss is null)
            {
                RejectSpawn(definition.Id, spawned,
                    $"Could not instantiate dungeon boss '{dungeonFloor.BossId}'.");
                return;
            }

            dungeonBoss.BossId = dungeonFloor.BossId;
            dungeonBoss.IsDungeonEchoBoss = true;
            dungeonBoss.DungeonEchoHealthMultiplier = 1.32f;
            dungeonBoss.DungeonEchoDamageMultiplier = 1.12f;
            dungeonBoss.Name = "DungeonEchoBoss_" + dungeonFloor.BossId.Replace('.', '_');
            dungeonBoss.Position = useAuthoredFloorHeight
                ? dungeonFloor.EncounterAnchor
                : ResolveGroundPosition(dungeonFloor.EncounterAnchor);
            _regionRoot.AddChild(dungeonBoss);

            if (!GodotObject.IsInstanceValid(dungeonBoss) || !dungeonBoss.HasOriginalActorVisual)
            {
                if (GodotObject.IsInstanceValid(dungeonBoss))
                    dungeonBoss.QueueFree();
                RejectSpawn(definition.Id, spawned,
                    $"Original rigged dungeon boss '{dungeonFloor.BossId}' failed to initialize.");
                return;
            }

            spawned.Add(dungeonBoss);
            GD.Print($"[EOTR][DUNGEON] Boss arena opened: {dungeonFloor.BossId} — " +
                $"{(LocaleService.Instance.IsRtl ? "صدى الزعيم" : "Dungeon Echo Boss")}.");
        }

        for (int index = 0; index < definition.EnemyArchetypes.Length; index++)
        {
            string archetype = definition.EnemyArchetypes[index];
            if (!ActorSceneCatalog.HasEnemy(archetype))
            {
                RejectSpawn(definition.Id, spawned,
                    $"Required original actor scene is missing for '{archetype}'.");
                return;
            }

            EnemyCharacter? enemy = _enemyTemplate.Instantiate<EnemyCharacter>();
            if (enemy is null)
            {
                RejectSpawn(definition.Id, spawned,
                    $"Could not instantiate the gameplay controller for '{archetype}'.");
                return;
            }

            Vector3 requested = definition.Anchor + SquadOffsets[index];
            Vector3 position = useAuthoredFloorHeight ? requested : ResolveGroundPosition(requested);
            enemy.Name = $"Encounter_{definition.Id.Replace('.', '_')}_{index + 1}";
            enemy.ArchetypeId = archetype;
            enemy.Position = position;
            enemy.ConfigurePatrol(
            [
                position + new Vector3(-1.8f, 0, 1.6f),
                position + new Vector3(1.8f, 0, -1.6f)
            ]);

            _regionRoot.AddChild(enemy);
            if (!GodotObject.IsInstanceValid(enemy) || !enemy.HasOriginalActorVisual)
            {
                if (GodotObject.IsInstanceValid(enemy))
                    enemy.QueueFree();

                RejectSpawn(definition.Id, spawned,
                    $"Original skinned visual failed to initialize for '{archetype}'.");
                return;
            }

            spawned.Add(enemy);
        }

        if (spawned.Count != MaxConcurrentEncounterActors)
        {
            RejectSpawn(definition.Id, spawned,
                "Encounter did not produce its full squad (three actors, including the original dungeon boss on final floors).");
            return;
        }

        _activeEncounters.Add(new ActiveEncounter
        {
            Id = definition.Id,
            Enemies = spawned
        });

        GD.Print($"[EOTR][ENCOUNTERS] Started '{definition.Id}' with " +
            $"{string.Join(", ", definition.EnemyArchetypes)}.");
    }

    private Vector3 ResolveGroundPosition(Vector3 requested)
    {
        if (_regionRoot?.GetWorld3D() is null)
            return requested;

        var query = PhysicsRayQueryParameters3D.Create(
            requested + Vector3.Up * 28f,
            requested - Vector3.Up * 28f,
            collisionMask: 1);
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;

        Godot.Collections.Dictionary hit =
            _regionRoot.GetWorld3D().DirectSpaceState.IntersectRay(query);

        if (!hit.TryGetValue("position", out Variant positionValue))
            return requested;

        Vector3 ground = positionValue.AsVector3();
        return new Vector3(requested.X, ground.Y + .03f, requested.Z);
    }

    private void ResolveCompletedEncounters()
    {
        foreach (ActiveEncounter encounter in _activeEncounters.ToArray())
        {
            bool allDefeated = encounter.Enemies.All(enemy =>
                !GodotObject.IsInstanceValid(enemy) || !enemy.IsAlive);

            if (!allDefeated)
                continue;

            if (WorldPersistentState.Instance.MarkEncounterCleared(encounter.Id))
            {
                WorldService.Instance.RecordEncounterCleared(_regionId, encounter.Id);
                GD.Print($"[EOTR][ENCOUNTERS] Cleared '{encounter.Id}'.");
                if (WorldDungeonCatalog.TryGetByEncounter(
                    encounter.Id, out WorldDungeonDefinition dungeon, out WorldDungeonFloorDefinition floor))
                {
                    QuestService.Instance.AddProgressBySignal(
                        "world.dungeon.floor_cleared." + dungeon.Id + "." + floor.Index);
                    WorldDungeonCatalog.TryCompleteDungeon(dungeon.Id);
                }
            }

            _activeEncounters.Remove(encounter);
        }
    }

    private void RejectSpawn(
        string encounterId,
        IEnumerable<EnemyCharacter> spawned,
        string reason)
    {
        foreach (EnemyCharacter enemy in spawned)
        {
            if (GodotObject.IsInstanceValid(enemy))
                enemy.QueueFree();
        }

        _failedEncounterIds.Add(encounterId);
        GD.PushError($"[EOTR][ENCOUNTERS] '{encounterId}' was not spawned: {reason}");
    }
}
