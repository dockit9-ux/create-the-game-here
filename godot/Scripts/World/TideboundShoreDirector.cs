using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Required coastal chapter between the Fivefold Resonance and the Citadel.
/// Persistent tide beacons unlock three sequenced waves built only from the
/// original Mire enemy rigs; each cleared wave is preserved in world save state.
/// </summary>
public partial class TideboundShoreDirector : Node
{
    private const string QuestId = "quest.campaign.tidebound_shore";
    private const string EncounterId = "encounter.mire.last_shore";
    private const double InterWaveDelay = 1.8;
    private static readonly string[] BeaconIds =
    [
        "mechanism.mire.tide_beacon.west",
        "mechanism.mire.tide_beacon.north",
        "mechanism.mire.tide_beacon.east"
    ];
    private static readonly Vector3[] BeaconPositions =
    [
        new(18f, 0, 25f),
        new(27f, 0, 34f),
        new(36f, 0, 25f)
    ];
    private static readonly string[][] Waves =
    [
        ["lurker", "stalker", "riftling"],
        ["arcanist", "rift_hunter", "ranger"],
        ["elite_guard", "wraith", "brute"]
    ];
    private static readonly Vector3[] SquadOffsets =
    [
        new(-3.1f, 0, 0),
        new(0, 0, 2.8f),
        new(3.1f, 0, 0)
    ];

    private readonly List<EnemyCharacter> _activeEnemies = [];
    private readonly List<WorldInteractable> _beacons = [];
    private WorldBuilder? _regionRoot;
    private PackedScene? _enemyTemplate;
    private bool _beaconsCreated;
    private bool _waveRunning;
    private bool _spawnFailed;
    private int _activeWaveIndex = -1;
    private double _interWaveRemaining;

    public static IReadOnlyList<string> BeaconMechanismIds => BeaconIds;
    public int ActivatedBeaconCount => BeaconIds.Count(id =>
        WorldPersistentState.Instance.IsMechanismActivated(id));
    public int EnemiesRemaining => _activeEnemies.Count(enemy =>
        GodotObject.IsInstanceValid(enemy) && enemy.IsAlive);
    public bool IsWaveRunning => _waveRunning;

    public override void _Ready()
    {
        _regionRoot = GetParent() as WorldBuilder;
        if (_regionRoot is null || _regionRoot.ActiveRegionId != "drowned_mire")
        {
            GD.PushError("[EOTR][SHORE] Director must be attached to Drowned Mire.");
            return;
        }
        if (!Validate(out string failure))
        {
            GD.PushError("[EOTR][SHORE] Mission content rejected: " + failure);
            return;
        }

        _enemyTemplate = GD.Load<PackedScene>("res://scenes/actors/enemy.tscn");
        if (_enemyTemplate is null)
        {
            GD.PushError("[EOTR][SHORE] Original enemy gameplay scene is missing.");
            return;
        }

        AddToGroup("tidebound_shore_directors");
        SetProcess(true);
        GD.Print("[EOTR][SHORE] Last Shore mission director is ready.");
    }

    public static bool Validate(out string failure)
    {
        failure = "";
        if (BeaconIds.Length != 3 ||
            BeaconIds.Distinct(StringComparer.Ordinal).Count() != 3 ||
            BeaconPositions.Length != BeaconIds.Length)
        {
            failure = "The Last Shore must define three unique tide-beacon anchors.";
            return false;
        }
        if (!GameCatalog.MapLocations.Any(item =>
            item.Id == "loc.mire.last_shore" &&
            item.RegionId == "drowned_mire" &&
            item.Kind == MapLocationKind.Secret))
        {
            failure = "The authored Last Shore map location is missing.";
            return false;
        }
        if (Waves.Length != 3 || Waves.Any(wave => wave.Length != 3) ||
            Waves.SelectMany(wave => wave).Any(id =>
                !GameCatalog.Enemies.ContainsKey(id) || !ActorSceneCatalog.HasEnemy(id)))
        {
            failure = "The coastal defence needs three waves of three original enemy rigs.";
            return false;
        }
        if (!GameCatalog.Quests.TryGetValue(QuestId, out QuestDefinition? quest) ||
            !quest.Objectives.Any(item => item.SignalId == "world.location_discovered.loc.mire.last_shore") ||
            !quest.Objectives.Any(item =>
                item.SignalId == "world.mire.tide_beacon_activated" && item.RequiredCount == 3) ||
            !quest.Objectives.Any(item => item.SignalId == "world.mire.last_shore_cleared"))
        {
            failure = "The Last Shore quest must require discovery, three beacons and the coast defence.";
            return false;
        }
        return true;
    }

    public override void _Process(double delta)
    {
        if (_regionRoot is null || !GodotObject.IsInstanceValid(_regionRoot) ||
            !IsCommittedRegion() || _spawnFailed ||
            !QuestService.Instance.ActiveQuests.ContainsKey(QuestId))
            return;

        PlayerCharacter? player = PlayerTargetResolver.Resolve(GetTree());
        if (player is null || !GodotObject.IsInstanceValid(player) ||
            !player.IsInsideTree() || !player.Visible || GameState.Instance.Health <= 0)
            return;

        EnsureBeaconsCreated();
        if (_waveRunning)
        {
            if (_activeEnemies.Any(enemy => GodotObject.IsInstanceValid(enemy) && enemy.IsAlive))
                return;
            CompleteActiveWave();
            return;
        }

        if (_interWaveRemaining > 0)
        {
            _interWaveRemaining = Math.Max(0, _interWaveRemaining - delta);
            return;
        }
        if (ActivatedBeaconCount < BeaconIds.Length)
            return;

        int nextWave = FindNextUnclearedWave();
        if (nextWave >= Waves.Length)
        {
            CompleteShorelineDefence();
            return;
        }
        if (IsNearShore(player.GlobalPosition, 24f))
            SpawnWave(nextWave);
    }

    private bool IsCommittedRegion() =>
        GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id) == "drowned_mire" &&
        GameCatalog.NormalizeRegionId(GameState.Instance.CurrentRegion) == "drowned_mire";

    private static bool IsNearShore(Vector3 position, float radius)
    {
        Vector2 player = new(position.X, position.Z);
        return player.DistanceSquaredTo(new Vector2(27f, 34f)) <= radius * radius;
    }

    private void EnsureBeaconsCreated()
    {
        if (_beaconsCreated || _regionRoot is null)
            return;
        for (int index = 0; index < BeaconIds.Length; index++)
        {
            var beacon = new WorldInteractable
            {
                Name = "LastShoreTideBeacon_" + (index + 1),
                Kind = WorldInteractable.InteractableKind.TideBeacon,
                Identifier = BeaconIds[index],
                Position = ResolveGroundPosition(BeaconPositions[index]),
                CollisionLayer = 1,
                CollisionMask = 1
            };
            beacon.AddChild(new CollisionShape3D
            {
                Name = "TideBeaconInteractionShape",
                Position = new Vector3(0, 1.05f, 0),
                Shape = new BoxShape3D { Size = new Vector3(1.75f, 2.3f, 1.75f) }
            });
            beacon.AddChild(new Label3D
            {
                Name = "TideBeaconLabel",
                Text = LocaleService.Instance.IsRtl ? "منارة المدّ " + (index + 1) : "TIDE BEACON " + (index + 1),
                Position = new Vector3(0, 3.05f, 0),
                FontSize = 18,
                OutlineSize = 5,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
                Modulate = new Color(.72f, .78f, .82f)
            });
            beacon.AddChild(new OmniLight3D
            {
                Name = "TideBeaconGlow",
                Position = new Vector3(0, 2.6f, 0),
                LightColor = new Color(.16f, .72f, .96f),
                OmniRange = 7.5f,
                LightEnergy = 0f,
                Visible = false
            });
            _regionRoot.AddChild(beacon);
            _beacons.Add(beacon);
        }
        _beaconsCreated = true;
    }

    private int FindNextUnclearedWave()
    {
        for (int index = 0; index < Waves.Length; index++)
            if (!WorldPersistentState.Instance.IsEncounterCleared(WaveEncounterId(index)))
                return index;
        return Waves.Length;
    }

    private static string WaveEncounterId(int index) =>
        EncounterId + ".wave." + (index + 1);

    private void SpawnWave(int waveIndex)
    {
        if (_regionRoot is null || _enemyTemplate is null ||
            waveIndex < 0 || waveIndex >= Waves.Length)
            return;
        var spawned = new List<EnemyCharacter>(3);

        for (int index = 0; index < Waves[waveIndex].Length; index++)
        {
            string archetype = Waves[waveIndex][index];
            EnemyCharacter? enemy = _enemyTemplate.Instantiate<EnemyCharacter>();
            if (enemy is null)
            {
                RejectWave(spawned, "Could not instantiate original enemy scene.");
                return;
            }
            Vector3 requested = new Vector3(27f, .1f, 39f) + SquadOffsets[index];
            enemy.Name = $"LastShore_Wave{waveIndex + 1}_{index + 1}_{archetype}";
            enemy.ArchetypeId = archetype;
            enemy.Position = ResolveGroundPosition(requested);
            enemy.ConfigurePatrol(
            [
                enemy.Position + new Vector3(-1.6f, 0, 1.3f),
                enemy.Position + new Vector3(1.6f, 0, -1.3f)
            ]);
            _regionRoot.AddChild(enemy);

            if (!GodotObject.IsInstanceValid(enemy) || !enemy.HasOriginalActorVisual)
            {
                if (GodotObject.IsInstanceValid(enemy))
                    enemy.QueueFree();
                RejectWave(spawned, "Original skinned enemy failed to initialize: " + archetype);
                return;
            }
            spawned.Add(enemy);
        }

        _activeEnemies.AddRange(spawned);
        _activeWaveIndex = waveIndex;
        _waveRunning = true;
        AudioManager.Instance.RaiseCombatAlert(true, 32f);
        GD.Print($"[EOTR][SHORE] Defence wave {waveIndex + 1}/{Waves.Length} started.");
    }

    private void CompleteActiveWave()
    {
        foreach (EnemyCharacter enemy in _activeEnemies)
            if (GodotObject.IsInstanceValid(enemy))
                enemy.QueueFree();
        _activeEnemies.Clear();
        if (_activeWaveIndex >= 0)
            WorldPersistentState.Instance.MarkEncounterCleared(WaveEncounterId(_activeWaveIndex));

        GD.Print($"[EOTR][SHORE] Defence wave {_activeWaveIndex + 1}/{Waves.Length} cleared.");
        _waveRunning = false;
        _interWaveRemaining = InterWaveDelay;
        _activeWaveIndex = -1;
    }

    private void CompleteShorelineDefence()
    {
        if (WorldPersistentState.Instance.IsEncounterCleared(EncounterId) ||
            !WorldPersistentState.Instance.MarkEncounterCleared(EncounterId))
            return;

        WorldService.Instance.RecordEncounterCleared("drowned_mire", EncounterId);
        QuestService.Instance.AddProgressBySignal("world.mire.last_shore_cleared");
        AudioManager.Instance.PlayOneShot("quest_complete", .82f);
        GD.Print("[EOTR][SHORE] The Drowned Choir has fallen; the passage to the Citadel is restored.");
    }

    private Vector3 ResolveGroundPosition(Vector3 requested)
    {
        if (_regionRoot?.GetWorld3D() is null)
            return requested;
        var query = PhysicsRayQueryParameters3D.Create(
            requested + Vector3.Up * 30f,
            requested - Vector3.Up * 30f,
            collisionMask: 1);
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;
        Godot.Collections.Dictionary hit =
            _regionRoot.GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (!hit.TryGetValue("position", out Variant hitPosition))
            return requested;
        Vector3 ground = hitPosition.AsVector3();
        return new Vector3(requested.X, ground.Y + .05f, requested.Z);
    }

    private void RejectWave(IEnumerable<EnemyCharacter> spawned, string reason)
    {
        foreach (EnemyCharacter enemy in spawned)
            if (GodotObject.IsInstanceValid(enemy))
                enemy.QueueFree();
        _spawnFailed = true;
        GD.PushError("[EOTR][SHORE] Coastal defence could not start safely: " + reason);
    }

    public string GetHudObjective(bool english)
    {
        if (!QuestService.Instance.ActiveQuests.ContainsKey(QuestId))
            return "";
        if (ActivatedBeaconCount < BeaconIds.Length)
            return english
                ? $"The Last Shore — awaken tide beacons ({ActivatedBeaconCount}/{BeaconIds.Length})"
                : $"الشاطئ الأخير — أيقظ منارات المدّ ({ActivatedBeaconCount}/{BeaconIds.Length})";
        if (_waveRunning)
            return english
                ? $"Drowned Choir — wave {_activeWaveIndex + 1}/{Waves.Length}: {EnemiesRemaining} remain"
                : $"جوقة الغارقين — الموجة {_activeWaveIndex + 1}/{Waves.Length}: تبقى {EnemiesRemaining}";
        if (_interWaveRemaining > 0)
            return english ? "The shore is holding — prepare for the next wave"
                : "الساحل صامد — استعد للموجة التالية";
        if (WorldPersistentState.Instance.IsEncounterCleared(EncounterId))
            return english ? "The Last Shore is secured — return to Salim"
                : "تم تأمين الشاطئ الأخير — عُد إلى سليم";
        return english ? "The Drowned Choir is approaching the shore"
            : "جوقة الغارقين تقترب من الشاطئ";
    }

    public override void _ExitTree()
    {
        SetProcess(false);
        foreach (EnemyCharacter enemy in _activeEnemies)
            if (GodotObject.IsInstanceValid(enemy))
                enemy.QueueFree();
        _activeEnemies.Clear();
        foreach (WorldInteractable beacon in _beacons)
            if (GodotObject.IsInstanceValid(beacon))
                beacon.QueueFree();
        _beacons.Clear();
        _waveRunning = false;
    }
}
