using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Streams optional multi-wave regional crisis events into the active authored
/// region. Only one crisis runs at a time, three original actors are alive per
/// wave, and completion/rewards are committed exactly once to the world save.
/// </summary>
public partial class RegionalCrisisDirector : Node
{
    private const double PollIntervalSeconds = .35;
    private const float ActivationRadius = 6.5f;
    private const float ActorSpacing = 2.8f;
    private const double InterWaveDelaySeconds = 1.35;
    private static readonly Vector3[] SquadOffsets =
    [
        new(-ActorSpacing, 0, -.5f),
        new(0, 0, ActorSpacing),
        new(ActorSpacing, 0, -.5f)
    ];

    private sealed class ActiveCrisis
    {
        public required RegionalCrisisDefinition Definition { get; init; }
        public readonly List<EnemyCharacter> Enemies = [];
        public int WaveIndex { get; set; }
        public bool WaitingForNextWave { get; set; }
        public double InterWaveRemaining { get; set; }
    }

    private string _regionId = "";
    private WorldBuilder? _regionRoot;
    private PackedScene? _enemyTemplate;
    private readonly Dictionary<string, Node3D> _beacons = new(StringComparer.Ordinal);
    private readonly HashSet<string> _failedEventIds = new(StringComparer.Ordinal);
    private ActiveCrisis? _active;
    private double _pollClock;

    public string RegionId => _regionId;
    public bool IsActive => _active is not null;
    public string ActiveEventId => _active?.Definition.Id ?? "";
    public int CurrentWave => _active is null ? 0 : _active.WaveIndex + 1;
    public int WaveCount => _active?.Definition.Waves.Count ?? 0;
    public int EnemiesRemaining => _active?.Enemies.Count(enemy =>
        GodotObject.IsInstanceValid(enemy) && enemy.IsAlive) ?? 0;
    public string? ActiveEventEnglishName => _active?.Definition.NameEnglish;
    public string? ActiveEventArabicName => _active?.Definition.NameArabic;

    public event Action? CrisisStateChanged;

    public void ConfigureRegion(string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException("Regional crisis director must be configured before entering the scene tree.");
        _regionId = GameCatalog.NormalizeRegionId(regionId);
    }

    public override void _Ready()
    {
        _regionRoot = GetParent() as WorldBuilder;
        if (_regionRoot is null ||
            GameCatalog.NormalizeRegionId(_regionRoot.ActiveRegionId) != _regionId)
        {
            GD.PushError("[EOTR][CRISIS] Director must be attached to its configured WorldBuilder.");
            return;
        }

        if (!RegionalCrisisCatalog.IsValid(out string failure))
        {
            GD.PushError("[EOTR][CRISIS] Crisis catalogue rejected: " + failure);
            return;
        }

        _enemyTemplate = GD.Load<PackedScene>("res://scenes/actors/enemy.tscn");
        if (_enemyTemplate is null)
        {
            GD.PushError("[EOTR][CRISIS] Original enemy gameplay scene is unavailable.");
            return;
        }

        foreach (RegionalCrisisDefinition crisis in RegionalCrisisCatalog.ForRegion(_regionId))
        {
            if (WorldPersistentState.Instance.IsRegionalCrisisCompleted(crisis.Id))
                continue;
            CreateBeacon(crisis);
        }

        AddToGroup("regional_crisis_directors");
        SetProcess(true);
        GD.Print($"[EOTR][CRISIS] {_regionId}: {_beacons.Count} optional three-wave crises registered.");
    }

    public override void _Process(double delta)
    {
        if (_regionRoot is null || !GodotObject.IsInstanceValid(_regionRoot) ||
            !IsCommittedRegion())
            return;

        if (_active is not null)
        {
            ProcessActiveCrisis(delta);
            return;
        }

        _pollClock += delta;
        if (_pollClock < PollIntervalSeconds)
            return;
        _pollClock = 0;

        PlayerCharacter? player = PlayerTargetResolver.Resolve(GetTree());
        if (player is null || !GodotObject.IsInstanceValid(player) ||
            !player.IsInsideTree() || !player.Visible || GameState.Instance.Health <= 0)
            return;

        RegionalCrisisDefinition? nearby = RegionalCrisisCatalog.ForRegion(_regionId)
            .FirstOrDefault(crisis =>
                !_failedEventIds.Contains(crisis.Id) &&
                !WorldPersistentState.Instance.IsRegionalCrisisCompleted(crisis.Id) &&
                IsNear(player.GlobalPosition, crisis.Anchor, ActivationRadius));

        if (nearby is not null)
            BeginCrisis(nearby);
    }

    private bool IsCommittedRegion() =>
        GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id) == _regionId &&
        GameCatalog.NormalizeRegionId(GameState.Instance.CurrentRegion) == _regionId;

    private static bool IsNear(Vector3 first, Vector3 second, float radius)
    {
        Vector2 a = new(first.X, first.Z);
        Vector2 b = new(second.X, second.Z);
        return a.DistanceSquaredTo(b) <= radius * radius;
    }

    private void CreateBeacon(RegionalCrisisDefinition crisis)
    {
        if (_regionRoot is null)
            return;

        Color color = RegionColor(_regionId);
        var root = new Node3D
        {
            Name = "RiftCrisisBeacon_" + crisis.Id.Replace('.', '_'),
            Position = crisis.Anchor
        };

        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(color.R, color.G, color.B, .76f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 1.35f,
            Roughness = .28f,
            Metallic = .12f
        };

        root.AddChild(new MeshInstance3D
        {
            Name = "CrisisBeaconBase",
            Mesh = new CylinderMesh
            {
                TopRadius = 1.05f,
                BottomRadius = 1.25f,
                Height = .12f,
                RadialSegments = 32
            },
            Position = new Vector3(0, .10f, 0),
            MaterialOverride = material
        });

        root.AddChild(new MeshInstance3D
        {
            Name = "CrisisBeaconPillar",
            Mesh = new CylinderMesh
            {
                TopRadius = .20f,
                BottomRadius = .38f,
                Height = 1.55f,
                RadialSegments = 20
            },
            Position = new Vector3(0, .91f, 0),
            MaterialOverride = material
        });

        var orbMaterial = new StandardMaterial3D
        {
            AlbedoColor = color.Lightened(.30f),
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 2.5f,
            Roughness = .18f
        };
        var orb = new MeshInstance3D
        {
            Name = "CrisisBeaconCore",
            Mesh = new SphereMesh { Radius = .46f, Height = .92f, RadialSegments = 24, Rings = 12 },
            Position = new Vector3(0, 1.85f, 0),
            MaterialOverride = orbMaterial
        };
        root.AddChild(orb);

        var label = new Label3D
        {
            Name = "CrisisBeaconLabel",
            Text = "RIFT CRISIS",
            Position = new Vector3(0, 2.70f, 0),
            FontSize = 32,
            OutlineSize = 8,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Modulate = new Color(1f, 1f, 1f, .94f)
        };
        root.AddChild(label);

        _regionRoot.AddChild(root);
        _beacons[crisis.Id] = root;

        Tween pulse = orb.CreateTween();
        pulse.SetLoops();
        pulse.TweenProperty(orb, "scale", Vector3.One * 1.18f, .62)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        pulse.TweenProperty(orb, "scale", Vector3.One, .62)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
    }

    private static Color RegionColor(string regionId) => regionId switch
    {
        "verdant_reach" => new Color(.28f, .92f, .45f),
        "ember_scar" => new Color(1f, .28f, .07f),
        "frostveil" => new Color(.34f, .83f, 1f),
        "drowned_mire" => new Color(.20f, .92f, .72f),
        "hollow_citadel" => new Color(.82f, .28f, 1f),
        _ => new Color(.62f, .36f, 1f)
    };

    private void BeginCrisis(RegionalCrisisDefinition crisis)
    {
        if (_active is not null || WorldPersistentState.Instance.IsRegionalCrisisCompleted(crisis.Id))
            return;

        _active = new ActiveCrisis { Definition = crisis };
        AudioManager.Instance.SetMusicState("combat", .7f);
        AudioManager.Instance.RaiseCombatAlert(false, 25f);
        CrisisStateChanged?.Invoke();

        GD.Print($"[EOTR][CRISIS] Started '{crisis.Id}' with three authored waves.");
        if (!SpawnWave(0))
            AbortCrisis("The first wave could not spawn all three original enemy actors.");
    }

    private void ProcessActiveCrisis(double delta)
    {
        if (_active is null)
            return;

        if (!_active.WaitingForNextWave)
        {
            bool waveCleared = _active.Enemies.All(enemy =>
                !GodotObject.IsInstanceValid(enemy) || !enemy.IsAlive);
            if (!waveCleared)
                return;

            _active.Enemies.Clear();
            if (_active.WaveIndex >= _active.Definition.Waves.Count - 1)
            {
                CompleteCrisis();
                return;
            }

            _active.WaitingForNextWave = true;
            _active.InterWaveRemaining = InterWaveDelaySeconds;
            CrisisStateChanged?.Invoke();
            return;
        }

        _active.InterWaveRemaining = Math.Max(0, _active.InterWaveRemaining - delta);
        if (_active.InterWaveRemaining > 0)
            return;

        _active.WaveIndex++;
        _active.WaitingForNextWave = false;
        if (!SpawnWave(_active.WaveIndex))
            AbortCrisis($"Wave {_active.WaveIndex + 1} could not spawn its original enemy squad.");
    }

    private bool SpawnWave(int waveIndex)
    {
        if (_active is null || _regionRoot is null || _enemyTemplate is null ||
            waveIndex < 0 || waveIndex >= _active.Definition.Waves.Count)
            return false;

        string[] archetypes = _active.Definition.Waves[waveIndex];
        if (archetypes.Length != 3)
            return false;

        var spawned = new List<EnemyCharacter>(3);
        for (int index = 0; index < archetypes.Length; index++)
        {
            string archetype = archetypes[index];
            if (!ActorSceneCatalog.HasEnemy(archetype))
            {
                CleanupSpawned(spawned);
                return false;
            }

            EnemyCharacter? enemy = _enemyTemplate.Instantiate<EnemyCharacter>();
            if (enemy is null)
            {
                CleanupSpawned(spawned);
                return false;
            }

            Vector3 desired = _active.Definition.Anchor + SquadOffsets[index];
            Vector3 position = ResolveGroundPosition(desired);
            enemy.Name = $"Crisis_{_active.Definition.Id.Replace('.', '_')}_W{waveIndex + 1}_{index + 1}";
            enemy.ArchetypeId = archetype;
            enemy.Position = position;
            enemy.ConfigurePatrol(
            [
                position + new Vector3(-1.6f, 0, 1.4f),
                position + new Vector3(1.6f, 0, -1.4f)
            ]);

            _regionRoot.AddChild(enemy);
            if (!GodotObject.IsInstanceValid(enemy) || !enemy.HasOriginalActorVisual)
            {
                if (GodotObject.IsInstanceValid(enemy))
                    enemy.QueueFree();
                CleanupSpawned(spawned);
                return false;
            }

            spawned.Add(enemy);
        }

        _active.Enemies.AddRange(spawned);
        CrisisStateChanged?.Invoke();
        AudioManager.Instance.RaiseCombatAlert(false, 20f);
        GD.Print($"[EOTR][CRISIS] {_active.Definition.Id}: wave {waveIndex + 1}/{_active.Definition.Waves.Count} spawned.");
        return true;
    }

    private Vector3 ResolveGroundPosition(Vector3 requested)
    {
        if (_regionRoot?.GetWorld3D() is null)
            return requested;

        var query = PhysicsRayQueryParameters3D.Create(
            requested + Vector3.Up * 24f,
            requested - Vector3.Up * 24f,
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

    private static void CleanupSpawned(IEnumerable<EnemyCharacter> enemies)
    {
        foreach (EnemyCharacter enemy in enemies)
        {
            if (GodotObject.IsInstanceValid(enemy))
                enemy.QueueFree();
        }
    }

    private void CompleteCrisis()
    {
        if (_active is null)
            return;

        RegionalCrisisDefinition completed = _active.Definition;
        if (!WorldPersistentState.Instance.MarkRegionalCrisisCompleted(completed.Id))
        {
            AbortCrisis("The crisis completion could not be committed to persistent world state.");
            return;
        }

        ProgressionService.Instance.AddExperience(completed.ExperienceReward);
        InventoryService.Instance.AddCurrency(completed.CurrencyReward);
        WorldService.Instance.RecordRegionalCrisisCompleted(_regionId, completed.Id);

        if (_beacons.TryGetValue(completed.Id, out Node3D? beacon) &&
            GodotObject.IsInstanceValid(beacon))
            beacon.QueueFree();

        _beacons.Remove(completed.Id);
        _active = null;
        AudioManager.Instance.PlayOneShot("quest_complete", .9f);
        AudioManager.Instance.SetMusicState("explore", 1.8f);
        CrisisStateChanged?.Invoke();

        GD.Print($"[EOTR][CRISIS] Completed '{completed.Id}': " +
            $"{completed.ExperienceReward} XP and {completed.CurrencyReward} currency.");
    }

    private void AbortCrisis(string reason)
    {
        if (_active is null)
            return;

        string id = _active.Definition.Id;
        CleanupSpawned(_active.Enemies);
        _failedEventIds.Add(id);
        _active = null;
        CrisisStateChanged?.Invoke();
        GD.PushError($"[EOTR][CRISIS] Event '{id}' aborted: {reason}");
    }

    public string GetHudObjective(bool english)
    {
        if (_active is null)
            return "";

        string title = english ? _active.Definition.NameEnglish : _active.Definition.NameArabic;
        int wave = _active.WaveIndex + 1;
        int count = _active.Definition.Waves.Count;
        int remaining = EnemiesRemaining;
        if (_active.WaitingForNextWave)
            return english
                ? $"{title} — wave {wave} cleared; prepare for {wave + 1}/{count}"
                : $"{title} — اكتملت الموجة {wave}؛ استعد للموجة {wave + 1}/{count}";

        return english
            ? $"{title} — wave {wave}/{count}: {remaining} enemies remain"
            : $"{title} — الموجة {wave}/{count}: تبقى {remaining} أعداء";
    }

    public override void _ExitTree()
    {
        SetProcess(false);
        foreach (Node3D beacon in _beacons.Values)
        {
            if (GodotObject.IsInstanceValid(beacon))
                beacon.QueueFree();
        }
        _beacons.Clear();
        if (_active is not null)
            CleanupSpawned(_active.Enemies);
        _active = null;
    }
}
