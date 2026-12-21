using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.UI;

namespace EchoesOfTheRift.World;

/// <summary>
/// Final playable chapter unlocked by the Fivefold Resonance. The gate is
/// save-aware, the encounter streams three original-rig enemy waves, and the
/// empowered Rift Sovereign is reused from the preserved Blender actor source.
/// </summary>
public partial class RiftConvergenceDirector : Node
{
    private const string FinalQuestId = "quest.campaign.rift_convergence";
    private const string FinalBossId = "boss.rift_sovereign";
    private const double InterWaveDelay = 1.8;
    public readonly record struct FinalBossChallengeProfile(
        float HealthMultiplier,
        float DamageMultiplier);

    private static readonly IReadOnlyDictionary<string, string[][]> FinalWaveRoutes =
        new Dictionary<string, string[][]>(StringComparer.Ordinal)
        {
            ["restored_dawn"] =
            [
                ["riftling", "ranger", "arcanist"],
                ["stalker", "wraith", "skyrake"],
                ["brute", "elite_guard", "rift_hunter"]
            ],
            ["fivefold_accord"] =
            [
                ["elite_guard", "rift_hunter", "arcanist"],
                ["brute", "skyrake", "wraith"],
                ["elite_guard", "rift_hunter", "arcanist"]
            ],
            ["sheltered_dawn"] =
            [
                ["elite_guard", "brute", "rift_hunter"],
                ["wraith", "arcanist", "skyrake"],
                ["brute", "rift_hunter", "elite_guard"]
            ]
        };

    private static readonly Vector3[] SquadOffsets =
    [
        new(-3.0f, 0, 0),
        new(0, 0, 2.8f),
        new(3.0f, 0, 0)
    ];

    private WorldBuilder? _regionRoot;
    private PackedScene? _enemyTemplate;
    private PackedScene? _bossTemplate;
    private WorldInteractable? _gate;
    private readonly List<EnemyCharacter> _activeEnemies = [];
    private BossCharacter? _finalBoss;
    private int _waveIndex;
    private bool _active;
    private bool _waitingForNextWave;
    private double _interWaveRemaining;
    private CampaignEndingProfile _endingProfile =
        NarrativeChoiceCatalog.ResolveCampaignEnding(new Dictionary<string, string>(StringComparer.Ordinal));

    public bool IsActive => _active;
    public CampaignEndingProfile EndingProfile => _endingProfile;
    public bool CanBeginFinalConvergence =>
        IsInsideTree() && IsCommittedRegion() &&
        !_active &&
        !WorldPersistentState.Instance.IsRiftConvergenceCompleted &&
        QuestService.Instance.ActiveQuests.ContainsKey(FinalQuestId);

    public int CurrentWave => _waveIndex + 1;
    public int WaveCount => GetFinalWaves(_endingProfile.Id).Length;

    public static string[][] GetFinalWaves(string endingId)
    {
        string normalized = endingId is "restored_dawn" or "sheltered_dawn"
            ? endingId
            : "fivefold_accord";
        return FinalWaveRoutes[normalized].Select(wave => wave.ToArray()).ToArray();
    }

    public static FinalBossChallengeProfile GetBossChallengeProfile(string endingId) =>
        endingId switch
        {
            "restored_dawn" => new FinalBossChallengeProfile(2.12f, 1.24f),
            "sheltered_dawn" => new FinalBossChallengeProfile(2.72f, 1.52f),
            _ => new FinalBossChallengeProfile(2.4f, 1.38f)
        };
    public int EnemiesRemaining => _activeEnemies.Count(enemy =>
        GodotObject.IsInstanceValid(enemy) && enemy.IsAlive);

    public override void _Ready()
    {
        _regionRoot = GetParent() as WorldBuilder;
        if (_regionRoot is null || _regionRoot.ActiveRegionId != "hollow_citadel")
        {
            GD.PushError("[EOTR][FINALE] Director must be attached to the Hollow Citadel WorldBuilder.");
            return;
        }

        if (!Validate(out string failure))
        {
            GD.PushError("[EOTR][FINALE] Final chapter content rejected: " + failure);
            return;
        }

        _enemyTemplate = GD.Load<PackedScene>("res://scenes/actors/enemy.tscn");
        _bossTemplate = GD.Load<PackedScene>("res://scenes/actors/boss.tscn");
        if (_enemyTemplate is null || _bossTemplate is null)
        {
            GD.PushError("[EOTR][FINALE] Enemy or boss gameplay scene is unavailable.");
            return;
        }

        AddToGroup("rift_convergence_directors");
        SetProcess(true);
        EnsureFinalGate();
    }

    public static bool Validate(out string failure)
    {
        failure = "";
        foreach (string endingId in new[] { "restored_dawn", "fivefold_accord", "sheltered_dawn" })
        {
            string[][] waves = GetFinalWaves(endingId);
            if (waves.Length != 3 ||
                waves.Any(wave => wave.Length != 3) ||
                waves.SelectMany(wave => wave).Any(archetype =>
                    !GameCatalog.Enemies.ContainsKey(archetype) ||
                    !ActorSceneCatalog.HasEnemy(archetype)))
            {
                failure = $"The '{endingId}' ending route must contain three complete waves of three original enemy actors.";
                return false;
            }
        }

        if (!NarrativeChoiceCatalog.Validate(out failure))
            return false;

        if (!GameCatalog.Bosses.Any(boss => boss.Id == FinalBossId) ||
            !ActorSceneCatalog.HasBoss(FinalBossId))
        {
            failure = "The original Rift Sovereign definition and Blender rig are required for the true ending.";
            return false;
        }

        return true;
    }

    public override void _Process(double delta)
    {
        if (_regionRoot is null || !GodotObject.IsInstanceValid(_regionRoot) ||
            !IsCommittedRegion())
            return;

        if (!_active)
        {
            EnsureFinalGate();
            return;
        }

        ProcessFinalEncounter(delta);
    }

    private bool IsCommittedRegion() =>
        GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id) == "hollow_citadel" &&
        GameCatalog.NormalizeRegionId(GameState.Instance.CurrentRegion) == "hollow_citadel";

    private void EnsureFinalGate()
    {
        if (_gate is not null && GodotObject.IsInstanceValid(_gate))
            return;
        if (_active || WorldPersistentState.Instance.IsRiftConvergenceCompleted ||
            !QuestService.Instance.ActiveQuests.ContainsKey(FinalQuestId) ||
            _regionRoot is null)
            return;

        MapLocationDefinition? location = GameCatalog.MapLocations.FirstOrDefault(item =>
            item.Id == "loc.citadel.final" &&
            item.RegionId == "hollow_citadel" &&
            item.Kind == MapLocationKind.LockedArea);
        if (location is null)
        {
            GD.PushError("[EOTR][FINALE] The authored final-rift map location is missing.");
            return;
        }

        var gate = new WorldInteractable
        {
            Name = "FivefoldConvergenceGate",
            Kind = WorldInteractable.InteractableKind.RiftConvergenceGate,
            Identifier = "world.rift_convergence.gate",
            Position = location.TravelPosition,
            CollisionLayer = 1,
            CollisionMask = 1
        };

        var outerMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(.34f, .18f, .82f),
            Metallic = .72f,
            Roughness = .2f,
            EmissionEnabled = true,
            Emission = new Color(.22f, .07f, .9f),
            EmissionEnergyMultiplier = 2.4f
        };
        var innerMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(.10f, .72f, .98f, .58f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Metallic = .28f,
            Roughness = .12f,
            EmissionEnabled = true,
            Emission = new Color(.04f, .48f, 1f),
            EmissionEnergyMultiplier = 3.1f
        };

        var outerRing = new MeshInstance3D
        {
            Name = "ConvergenceOuterRing",
            Mesh = new TorusMesh
            {
                InnerRadius = .15f,
                OuterRadius = 1.72f,
                Rings = 40,
                RingSegments = 12
            },
            Position = new Vector3(0, 2.05f, 0),
            RotationDegrees = new Vector3(90, 0, 0),
            MaterialOverride = outerMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        gate.AddChild(outerRing);

        var innerRing = new MeshInstance3D
        {
            Name = "ConvergenceInnerRing",
            Mesh = new TorusMesh
            {
                InnerRadius = .08f,
                OuterRadius = 1.38f,
                Rings = 32,
                RingSegments = 10
            },
            Position = new Vector3(0, 2.05f, -.06f),
            RotationDegrees = new Vector3(90, 0, 25),
            MaterialOverride = innerMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        gate.AddChild(innerRing);

        gate.AddChild(new MeshInstance3D
        {
            Name = "ConvergenceCore",
            Mesh = new SphereMesh
            {
                Radius = 1.04f,
                Height = 2.08f,
                RadialSegments = 32,
                Rings = 20
            },
            Position = new Vector3(0, 2.05f, .12f),
            Scale = new Vector3(.82f, 1.42f, .12f),
            MaterialOverride = innerMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        var platformMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(.13f, .12f, .25f),
            Metallic = .88f,
            Roughness = .3f,
            EmissionEnabled = true,
            Emission = new Color(.13f, .04f, .3f),
            EmissionEnergyMultiplier = .7f
        };
        gate.AddChild(new MeshInstance3D
        {
            Name = "ConvergenceDais",
            Mesh = new CylinderMesh
            {
                TopRadius = 2.0f,
                BottomRadius = 2.25f,
                Height = .24f,
                RadialSegments = 48
            },
            Position = new Vector3(0, .12f, 0),
            MaterialOverride = platformMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On
        });

        gate.AddChild(new Label3D
        {
            Name = "ConvergenceTitle",
            Text = LocaleService.Instance.IsRtl ? "الصدع الأخير" : "THE FINAL RIFT",
            Position = new Vector3(0, 4.45f, 0),
            FontSize = 36,
            OutlineSize = 8,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Modulate = new Color(.9f, .91f, 1f, .98f)
        });

        gate.AddChild(new CollisionShape3D
        {
            Name = "ConvergenceGateInteractionShape",
            Position = new Vector3(0, 1.85f, 0),
            Shape = new BoxShape3D { Size = new Vector3(3.5f, 4.2f, 1.8f) }
        });

        _regionRoot.AddChild(gate);
        _gate = gate;

        Tween rotation = outerRing.CreateTween();
        rotation.SetLoops();
        rotation.TweenProperty(outerRing, "rotation:y", Mathf.Pi * 2f, 12.0);
        Tween counterRotation = innerRing.CreateTween();
        counterRotation.SetLoops();
        counterRotation.TweenProperty(innerRing, "rotation:z", -Mathf.Pi * 2f, 8.5);
        Tween pulse = gate.CreateTween();
        pulse.SetLoops();
        pulse.TweenProperty(gate, "scale", Vector3.One * 1.035f, .95)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        pulse.TweenProperty(gate, "scale", Vector3.One, .95)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);

        GD.Print("[EOTR][FINALE] The Fivefold Convergence gate has awakened.");
    }

    public bool TryBeginFinalConvergence()
    {
        if (!CanBeginFinalConvergence ||
            _enemyTemplate is null ||
            _regionRoot is null)
            return false;

        _endingProfile = NarrativeChoiceCatalog.ResolveCampaignEnding(QuestService.Instance.StoryChoices);
        if (_endingProfile.Id == "unresolved")
        {
            GD.PushError("[EOTR][FINALE] The true ending cannot begin with unresolved regional decisions.");
            return false;
        }

        _active = true;
        _waveIndex = 0;
        _waitingForNextWave = false;
        _interWaveRemaining = 0;
        _activeEnemies.Clear();

        if (_gate is not null && GodotObject.IsInstanceValid(_gate))
            _gate.QueueFree();
        _gate = null;

        QuestService.Instance.AddProgressBySignal("world.rift_convergence.started");
        AudioManager.Instance.SetMusicState("boss", 1.0f);
        AudioManager.Instance.RaiseCombatAlert(true, 45f);
        GD.Print($"[EOTR][FINALE] Final convergence started on '{_endingProfile.Id}' route: {WaveCount} choice-shaped waves, then the Rift Sovereign.");
        if (!SpawnWave(_waveIndex))
        {
            AbortFinalConvergence("The first original enemy wave could not be spawned.");
            return false;
        }

        return true;
    }

    private void ProcessFinalEncounter(double delta)
    {
        if (_finalBoss is not null)
        {
            if (!GodotObject.IsInstanceValid(_finalBoss) || _finalBoss.IsDefeated)
                CompleteFinalConvergence();
            return;
        }

        bool waveCleared = _activeEnemies.All(enemy =>
            !GodotObject.IsInstanceValid(enemy) || !enemy.IsAlive);
        if (!_waitingForNextWave)
        {
            if (!waveCleared)
                return;

            _activeEnemies.Clear();
            if (_waveIndex >= WaveCount - 1)
            {
                SpawnFinalBoss();
                return;
            }

            _waitingForNextWave = true;
            _interWaveRemaining = InterWaveDelay;
            return;
        }

        _interWaveRemaining = Math.Max(0, _interWaveRemaining - delta);
        if (_interWaveRemaining > 0)
            return;

        _waveIndex++;
        _waitingForNextWave = false;
        if (!SpawnWave(_waveIndex))
            AbortFinalConvergence($"Final wave {_waveIndex + 1} could not be spawned.");
    }

    private bool SpawnWave(int waveIndex)
    {
        string[][] waves = GetFinalWaves(_endingProfile.Id);
        if (_regionRoot is null || _enemyTemplate is null ||
            waveIndex < 0 || waveIndex >= waves.Length)
            return false;

        var spawned = new List<EnemyCharacter>(3);
        for (int index = 0; index < waves[waveIndex].Length; index++)
        {
            string archetype = waves[waveIndex][index];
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

            Vector3 desired = new Vector3(0, .1f, 12.0f) + SquadOffsets[index];
            Vector3 position = ResolveGroundPosition(desired);
            enemy.Name = $"FinalRift_W{waveIndex + 1}_{index + 1}_{archetype}";
            enemy.ArchetypeId = archetype;
            enemy.Position = position;
            enemy.ConfigurePatrol(
            [
                position + new Vector3(-1.4f, 0, 1.1f),
                position + new Vector3(1.4f, 0, -1.1f)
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

        _activeEnemies.AddRange(spawned);
        AudioManager.Instance.RaiseCombatAlert(true, 35f);
        GD.Print($"[EOTR][FINALE] {_endingProfile.Id} route wave {waveIndex + 1}/{waves.Length} spawned with three original actors.");
        return true;
    }

    private void SpawnFinalBoss()
    {
        if (_regionRoot is null || _bossTemplate is null)
        {
            AbortFinalConvergence("The original Rift Sovereign gameplay scene is unavailable.");
            return;
        }

        BossCharacter? boss = _bossTemplate.Instantiate<BossCharacter>();
        if (boss is null)
        {
            AbortFinalConvergence("The Rift Sovereign controller could not be instantiated.");
            return;
        }

        boss.BossId = FinalBossId;
        boss.IsDungeonEchoBoss = true;
        boss.IsFinalConvergenceBoss = true;
        FinalBossChallengeProfile challenge = GetBossChallengeProfile(_endingProfile.Id);
        boss.DungeonEchoHealthMultiplier = challenge.HealthMultiplier;
        boss.DungeonEchoDamageMultiplier = challenge.DamageMultiplier;
        boss.Name = "RiftSovereign_FinalConvergence";
        boss.Position = ResolveGroundPosition(new Vector3(0, .1f, 12.0f));
        _regionRoot.AddChild(boss);

        if (!GodotObject.IsInstanceValid(boss) || !boss.HasOriginalActorVisual)
        {
            if (GodotObject.IsInstanceValid(boss))
                boss.QueueFree();
            AbortFinalConvergence("The original Rift Sovereign Blender rig failed to initialize.");
            return;
        }

        _finalBoss = boss;
        GD.Print($"[EOTR][FINALE] Empowered Rift Sovereign on '{_endingProfile.Id}' route: health x{challenge.HealthMultiplier:0.00}, damage x{challenge.DamageMultiplier:0.00}, three authored phases.");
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
        return new Vector3(requested.X, ground.Y + .035f, requested.Z);
    }

    private static void CleanupSpawned(IEnumerable<EnemyCharacter> enemies)
    {
        foreach (EnemyCharacter enemy in enemies)
            if (GodotObject.IsInstanceValid(enemy))
                enemy.QueueFree();
    }

    private void CompleteFinalConvergence()
    {
        if (!_active || WorldPersistentState.Instance.IsRiftConvergenceCompleted)
            return;

        _active = false;
        _finalBoss = null;
        _activeEnemies.Clear();
        _waitingForNextWave = false;

        if (!WorldPersistentState.Instance.MarkRiftConvergenceCompleted())
            return;

        ProgressionService.Instance.AddExperience(2600);
        InventoryService.Instance.AddCurrency(1800);
        QuestService.Instance.AddProgressBySignal("world.rift_convergence.completed");
        SaveService.Instance.RequestAutosave();
        AudioManager.Instance.PlayOneShot("quest_complete", 1.0f);
        AudioManager.Instance.SetMusicState("explore", 3.0f);

        var ending = new RiftConvergenceEnding
        {
            Name = "RiftConvergenceEnding"
        };
        _regionRoot?.AddChild(ending);
        GD.Print("[EOTR][FINALE] The Rift Sovereign was defeated. The true ending is now saved.");
    }

    private void AbortFinalConvergence(string reason)
    {
        CleanupSpawned(_activeEnemies);
        _activeEnemies.Clear();
        if (_finalBoss is not null && GodotObject.IsInstanceValid(_finalBoss))
            _finalBoss.QueueFree();
        _finalBoss = null;
        _active = false;
        _waitingForNextWave = false;
        EnsureFinalGate();
        GD.PushError("[EOTR][FINALE] Encounter aborted safely: " + reason);
    }

    public string GetHudObjective(bool english)
    {
        if (!_active)
            return "";

        if (_finalBoss is not null && GodotObject.IsInstanceValid(_finalBoss))
        {
            string name = english ? "Rift Sovereign — Final Form" : "سيد الصدع — الصورة النهائية";
            return $"{name} — phase {_finalBoss.CurrentPhase}/3: {_finalBoss.Health:0}/{_finalBoss.MaxHealth:0}";
        }

        if (_waitingForNextWave)
            return english
                ? $"Final Convergence — wave {_waveIndex + 1} cleared; prepare for {_waveIndex + 2}/{WaveCount}"
                : $"الصدع الأخير — اكتملت الموجة {_waveIndex + 1}؛ استعد للموجة {_waveIndex + 2}/{WaveCount}";

        return english
            ? $"Final Convergence — {_endingProfile.Id} route, wave {_waveIndex + 1}/{WaveCount}: {EnemiesRemaining} enemies remain"
            : $"الصدع الأخير — مسار {_endingProfile.Id}، الموجة {_waveIndex + 1}/{WaveCount}: تبقى {EnemiesRemaining} أعداء";
    }

    public override void _ExitTree()
    {
        SetProcess(false);
        CleanupSpawned(_activeEnemies);
        _activeEnemies.Clear();
        if (_finalBoss is not null && GodotObject.IsInstanceValid(_finalBoss))
            _finalBoss.QueueFree();
        _finalBoss = null;
        _active = false;
    }
}
