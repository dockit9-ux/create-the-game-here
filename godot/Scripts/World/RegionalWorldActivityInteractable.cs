using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Player-facing activity site. Each challenge has authored enemy waves, a
/// persistent pending-reward state, a one-time completion reward and quest
/// signals that remain useful even before the player accepts a related quest.
/// </summary>
public partial class RegionalWorldActivityInteractable : StaticBody3D, IWorldInteractable
{
    private RegionalActivityDefinition _definition = null!;
    private readonly List<EnemyCharacter> _activeEnemies = [];
    private Node3D? _markerVisual;
    private bool _active;
    private bool _awaitingReward;
    private bool _completed;
    private int _waveIndex = -1;
    private float _waveDelay;

    public string ActivityId => _definition?.Id ?? "";
    public int ActiveWave => _waveIndex + 1;
    public int WaveCount => _definition?.Waves.Length ?? 0;
    public bool IsActive => _active;
    public bool IsCompleted => _completed;
    public bool HasPendingReward => _awaitingReward;
    public bool IsRegionalWeatherEvent =>
        _definition?.Type == RegionalActivityType.WeatherCrisis;
    public bool IsWeatherAvailable =>
        !IsRegionalWeatherEvent ||
        (string.Equals(
            GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id),
            _definition.RegionId, StringComparison.Ordinal) &&
         RegionalActivityCatalog.IsWeatherEligible(
            _definition, WorldService.Instance.CurrentWeather));

    public void Configure(RegionalActivityDefinition definition)
    {
        if (IsInsideTree())
            throw new InvalidOperationException("Configure the activity before adding it to the scene tree.");
        _definition = definition ?? throw new ArgumentNullException(nameof(definition));
    }

    public override void _Ready()
    {
        if (_definition is null)
        {
            GD.PushError("[EOTR][WORLD_ACTIVITY] Activity node entered the tree without a definition.");
            QueueFree();
            return;
        }

        CollisionLayer = WorldInteractionLayers.Interactable;
        CollisionMask = 0;
        AddToGroup("regional_world_activities");

        _completed = WorldService.Instance.HasPersistentFlag(
            RegionalActivityCatalog.CompletedFlag(_definition.Id));
        _awaitingReward = !_completed && WorldService.Instance.HasPersistentFlag(
            RegionalActivityCatalog.PendingRewardFlag(_definition.Id));
        CreateMarkerVisual();
        UpdateMarkerVisibility();
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        UpdateMarkerVisibility();
        if (_markerVisual is not null && GodotObject.IsInstanceValid(_markerVisual))
            _markerVisual.RotateY((float)delta * (_active ? 1.45f : .34f));

        if (!_active)
            return;

        if (_activeEnemies.Any(enemy =>
            GodotObject.IsInstanceValid(enemy) && enemy.IsAlive))
            return;

        // A deliberate pause between waves lets the player read the next spawn cue.
        if (_waveDelay <= 0f)
        {
            _waveDelay = 1.15f;
            QuestSignalBus.Publish(
            IsRegionalWeatherEvent
                ? "world.regional_event.wave_cleared"
                : "world.activity.wave_cleared", 1);
            return;
        }

        _waveDelay = Math.Max(0f, _waveDelay - (float)delta);
        if (_waveDelay > 0f)
            return;

        int nextWave = _waveIndex + 1;
        if (nextWave < _definition.Waves.Length)
        {
            if (!SpawnWave(nextWave))
                AbortEncounter();
            return;
        }

        ClearEncounter();
    }

    public bool CanInteract(PlayerCharacter interactor)
    {
        if (_active || _completed || _definition is null)
            return false;
        // A reward earned during the event remains claimable even after the
        // weather changes; only starting a fresh crisis requires its weather.
        return (_awaitingReward || IsWeatherAvailable) && CanAcceptReward();
    }

    public string GetPrompt(PlayerCharacter interactor)
    {
        bool english = !LocaleService.Instance.IsRtl;
        if (_completed)
            return "";
        if (_active)
        {
            int remaining = _activeEnemies.Count(enemy =>
                GodotObject.IsInstanceValid(enemy) && enemy.IsAlive);
            return english
                ? $"Wave {Math.Max(1, ActiveWave)}/{WaveCount} — defeat the remaining enemies ({remaining})"
                : $"الموجة {Math.Max(1, ActiveWave)}/{WaveCount} — اهزم الأعداء المتبقين ({remaining})";
        }
        if (_awaitingReward)
            return CanAcceptReward()
                ? (english ? "Claim the regional relic reward" : "استلم مكافأة أثر المنطقة")
                : (english ? "Reward ready — make room in your inventory" : "المكافأة جاهزة — أفرغ مساحة في الحقيبة");
        if (!IsWeatherAvailable)
            return "";
        if (!CanAcceptReward())
            return english
                ? "Inventory full — make room before starting"
                : "الحقيبة ممتلئة — أفرغ مساحة قبل البدء";

        string name = english ? _definition.NameEnglish : _definition.NameArabic;
        return english
            ? $"Begin: {name} • {_definition.Waves.Length} waves"
            : $"ابدأ: {name} • {_definition.Waves.Length} موجات";
    }

    public bool Interact(PlayerCharacter interactor)
    {
        if (!CanInteract(interactor))
            return false;

        if (_awaitingReward)
            return ClaimReward();

        return BeginEncounter();
    }

    private bool BeginEncounter()
    {
        if (_active || _completed || _awaitingReward)
            return false;

        _active = true;
        _waveIndex = -1;
        _waveDelay = 0f;
        if (!SpawnWave(0))
        {
            _active = false;
            _waveIndex = -1;
            return false;
        }

        string title = _definition.Type == RegionalActivityType.WeatherCrisis
            ? (LocaleService.Instance.IsRtl ? "إنذار القرية" : "Village Under Threat")
            : (LocaleService.Instance.IsRtl ? "بدأ تحدي المنطقة" : "Regional Challenge");
        RegionalActivityPresentation.Spawn(
            GetParent(), GlobalPosition, _definition.ThemeColor, false, title);
        AudioManager.Instance.PlaySpatialCue(
            "boss_telegraph", GlobalPosition + Vector3.Up, .66f, maxDistance: 56f);

        string signalPrefix = IsRegionalWeatherEvent
            ? "world.regional_event."
            : "world.activity.";

        // Weather crises are authored as linked story quests. Accept the quest
        // at the moment the player answers the village call, then publish its
        // start signal so the objective is visible and immediately advances.
        if (IsRegionalWeatherEvent &&
            !string.IsNullOrWhiteSpace(_definition.LinkedQuestId) &&
            !QuestService.Instance.CompletedQuests.Contains(_definition.LinkedQuestId) &&
            !QuestService.Instance.ActiveQuests.ContainsKey(_definition.LinkedQuestId))
        {
            if (!QuestService.Instance.Accept(_definition.LinkedQuestId))
            {
                GD.PushError(
                    $"[EOTR][WORLD_ACTIVITY] Could not activate linked village quest '{_definition.LinkedQuestId}'.");
                AbortEncounter();
                return false;
            }
        }

        QuestSignalBus.Publish(signalPrefix + "started", 1);
        QuestSignalBus.Publish(signalPrefix + "started.region." + _definition.RegionId, 1);
        return true;
    }

    private bool SpawnWave(int waveIndex)
    {
        if (waveIndex < 0 || waveIndex >= _definition.Waves.Length ||
            GetParent() is not Node3D regionRoot)
            return false;

        PackedScene? enemyTemplate = ResourceLoader.Load<PackedScene>(
            "res://scenes/actors/enemy.tscn");
        if (enemyTemplate is null)
        {
            GD.PushError("[EOTR][WORLD_ACTIVITY] Enemy controller scene is missing.");
            return false;
        }

        string[] wave = _definition.Waves[waveIndex];
        var spawned = new List<EnemyCharacter>(wave.Length);
        _activeEnemies.Clear();

        for (int index = 0; index < wave.Length; index++)
        {
            string archetype = wave[index];
            if (!ActorSceneCatalog.HasEnemy(archetype))
            {
                foreach (EnemyCharacter actor in spawned)
                    if (GodotObject.IsInstanceValid(actor))
                        actor.QueueFree();
                GD.PushError($"[EOTR][WORLD_ACTIVITY] Original enemy '{archetype}' is unavailable.");
                return false;
            }

            EnemyCharacter? enemy = enemyTemplate.Instantiate<EnemyCharacter>();
            if (enemy is null)
            {
                foreach (EnemyCharacter actor in spawned)
                    if (GodotObject.IsInstanceValid(actor))
                        actor.QueueFree();
                return false;
            }

            enemy.ArchetypeId = archetype;
            enemy.Name = $"ActivityEnemy_{_definition.Id.Replace('.', '_')}_W{waveIndex + 1}_{index + 1}";

            float angle = Mathf.Tau * (index + (waveIndex * .41f)) / Math.Max(1, wave.Length);
            float radius = 4.3f + (index % 2) * .85f;
            Vector3 offset = new(
                Mathf.Cos(angle) * radius,
                .12f,
                Mathf.Sin(angle) * radius);
            Vector3 localSpawn = regionRoot.ToLocal(GlobalPosition + offset);
            enemy.Position = localSpawn;
            enemy.ConfigurePatrol(
            [
                localSpawn + new Vector3(1.6f, 0f, .8f),
                localSpawn + new Vector3(-1.6f, 0f, -.8f)
            ]);

            regionRoot.AddChild(enemy);
            if (!GodotObject.IsInstanceValid(enemy) ||
                !enemy.IsInsideTree() || !enemy.HasOriginalActorVisual)
            {
                if (GodotObject.IsInstanceValid(enemy))
                    enemy.QueueFree();
                foreach (EnemyCharacter actor in spawned)
                    if (GodotObject.IsInstanceValid(actor))
                        actor.QueueFree();
                GD.PushError(
                    $"[EOTR][WORLD_ACTIVITY] Enemy '{archetype}' failed original-rig validation.");
                return false;
            }

            RegionDifficultyProfile difficulty =
                RegionPopulationCatalog.DifficultyFor(_definition.RegionId);
            float wavePressure = 1.08f + waveIndex * .09f;
            enemy.ApplyEncounterScaling(
                difficulty.Health * wavePressure,
                difficulty.Damage * wavePressure,
                difficulty.Movement);
            enemy.AddToGroup("regional_activity_enemies");
            spawned.Add(enemy);
        }

        _activeEnemies.AddRange(spawned);
        _waveIndex = waveIndex;

        if (waveIndex > 0)
        {
            string waveTitle = LocaleService.Instance.IsRtl
                ? $"الموجة {_waveIndex + 1} من {_definition.Waves.Length}"
                : $"Wave {_waveIndex + 1} of {_definition.Waves.Length}";
            RegionalActivityPresentation.Spawn(
                GetParent(), GlobalPosition, _definition.ThemeColor, false, waveTitle);
        }
        AudioManager.Instance.PlaySpatialCue(
            "discovery", GlobalPosition + Vector3.Up * .8f, .48f, maxDistance: 44f);
        return true;
    }

    private void AbortEncounter()
    {
        foreach (EnemyCharacter enemy in _activeEnemies)
        {
            if (GodotObject.IsInstanceValid(enemy) && enemy.IsInsideTree())
                enemy.QueueFree();
        }
        _activeEnemies.Clear();
        _active = false;
        _awaitingReward = false;
        _waveIndex = -1;
        _waveDelay = 0f;
        GD.PushError($"[EOTR][WORLD_ACTIVITY] Encounter '{_definition.Id}' was safely rolled back after a spawn failure.");
    }

    private void ClearEncounter()
    {
        _active = false;
        _awaitingReward = true;
        _waveDelay = 0f;
        WorldService.Instance.SetPersistentFlag(
            RegionalActivityCatalog.PendingRewardFlag(_definition.Id));
        string title = LocaleService.Instance.IsRtl ? "اكتمل تحدي المنطقة" : "Regional Challenge Cleared";
        RegionalActivityPresentation.Spawn(
            GetParent(), GlobalPosition, _definition.ThemeColor, true, title);
        AudioManager.Instance.PlaySpatialCue(
            "discovery", GlobalPosition + Vector3.Up * 1.1f, .92f, maxDistance: 58f);
        string signalPrefix = IsRegionalWeatherEvent
            ? "world.regional_event."
            : "world.activity.";
        QuestSignalBus.Publish(signalPrefix + "cleared", 1);
        QuestSignalBus.Publish(signalPrefix + "cleared.region." + _definition.RegionId, 1);
    }

    private bool ClaimReward()
    {
        if (!_awaitingReward || _completed || !CanAcceptReward())
            return false;

        InventoryService inventory = InventoryService.Instance;
        if (!inventory.AddItem(_definition.RewardItemId, _definition.RewardItemCount))
            return false;

        inventory.AddCurrency(_definition.CurrencyReward);
        ProgressionService.Instance.AddExperience(_definition.ExperienceReward);

        _awaitingReward = false;
        _completed = true;
        WorldService.Instance.SetPersistentFlag(
            RegionalActivityCatalog.PendingRewardFlag(_definition.Id), false);
        WorldService.Instance.SetPersistentFlag(
            RegionalActivityCatalog.CompletedFlag(_definition.Id), true);

        string signalPrefix = IsRegionalWeatherEvent
            ? "world.regional_event."
            : "world.activity.";
        QuestSignalBus.Publish(signalPrefix + "completed", 1);
        QuestSignalBus.Publish(signalPrefix + "completed.region." + _definition.RegionId, 1);
        QuestSignalBus.Publish(signalPrefix + "completed." + _definition.Id, 1);
        QuestSignalBus.Publish(
            signalPrefix + "completed.type." + _definition.Type.ToString().ToLowerInvariant(), 1);

        if (IsRegionalWeatherEvent)
        {
            WorldService.Instance.SetPersistentFlag(
                RegionalActivityCatalog.VillageProtectedFlag(_definition.RegionId));
            QuestSignalBus.Publish(
                RegionalActivityCatalog.VillageProtectedFlag(_definition.RegionId), 1);
        }

        AudioManager.Instance.PlaySpatialCue(
            "chest_open", GlobalPosition + Vector3.Up, .86f, maxDistance: 42f);
        if (_markerVisual is not null)
            _markerVisual.Visible = false;
        GD.Print(
            $"[EOTR][WORLD_ACTIVITY] Completed '{_definition.Id}': " +
            $"{_definition.ExperienceReward} XP, {_definition.CurrencyReward} currency, " +
            $"{_definition.RewardItemCount}x {_definition.RewardItemId}.");
        return true;
    }

    private bool CanAcceptReward() =>
        !string.IsNullOrWhiteSpace(_definition.RewardItemId) &&
        InventoryService.Instance.CanAddItem(
            GameCatalog.NormalizeItemId(_definition.RewardItemId),
            Math.Max(1, _definition.RewardItemCount));

    private void UpdateMarkerVisibility()
    {
        if (_markerVisual is null || !GodotObject.IsInstanceValid(_markerVisual))
            return;

        bool visible = !_completed &&
            (_active || _awaitingReward || IsWeatherAvailable);
        if (_markerVisual.Visible != visible)
            _markerVisual.Visible = visible;
    }

    private void CreateMarkerVisual()
    {
        _markerVisual = new Node3D { Name = "RegionalActivityMarker" };
        AddChild(_markerVisual);

        StandardMaterial3D material = new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(
                _definition.ThemeColor.R,
                _definition.ThemeColor.G,
                _definition.ThemeColor.B,
                .9f),
            EmissionEnabled = true,
            Emission = _definition.ThemeColor,
            EmissionEnergyMultiplier = 2.1f,
            Metallic = .08f,
            Roughness = .32f
        };

        var outerMesh = new TorusMesh
        {
            InnerRadius = .82f,
            OuterRadius = 1f,
            Rings = 10,
            RingSegments = 28
        };
        outerMesh.SurfaceSetMaterial(0, material);
        _markerVisual.AddChild(new MeshInstance3D
        {
            Name = "ActivitySigilOuter",
            Mesh = outerMesh,
            MaterialOverride = material,
            Position = new Vector3(0f, .12f, 0f),
            Scale = new Vector3(.8f, 1f, .8f)
        });

        var innerMesh = new TorusMesh
        {
            InnerRadius = .68f,
            OuterRadius = 1f,
            Rings = 8,
            RingSegments = 24
        };
        innerMesh.SurfaceSetMaterial(0, material);
        _markerVisual.AddChild(new MeshInstance3D
        {
            Name = "ActivitySigilInner",
            Mesh = innerMesh,
            MaterialOverride = material,
            Position = new Vector3(0f, .16f, 0f),
            Rotation = new Vector3(0f, .7f, 0f),
            Scale = new Vector3(.54f, 1f, .54f)
        });

        var coreMesh = new CylinderMesh
        {
            TopRadius = .045f,
            BottomRadius = .12f,
            Height = 1.05f,
            RadialSegments = 12
        };
        coreMesh.SurfaceSetMaterial(0, material);
        _markerVisual.AddChild(new MeshInstance3D
        {
            Name = "ActivityRiftEmblem",
            Mesh = coreMesh,
            MaterialOverride = material,
            Position = new Vector3(0f, .7f, 0f),
            Scale = new Vector3(1f, .85f, 1f)
        });
    }
}
