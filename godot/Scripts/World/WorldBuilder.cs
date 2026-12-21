using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

public readonly record struct InteriorReflectionProbeProfile(Vector3 Center, Vector3 Size);

/// <summary>
/// Runtime region wrapper shared by all five authored regions. It asynchronously
/// loads a Godot-derived scene built from the original Blender FBX batch, rejects
/// missing geometry/collision, and only then exposes the region as ready to the
/// WorldRegionLoader. No placeholder environment is created.
/// </summary>
public partial class WorldBuilder : Node3D, IWorldRegionScene
{
    private const int ThreadLoadInProgress = 1;
    private const int ThreadLoadFailed = 2;
    private const int ThreadLoadLoaded = 3;

    private string _configuredRegionId = "";
    private string _pendingArtScenePath = "";
    private bool _importRequestStarted;
    private bool _compositionComplete;
    private RegionDefinition _region = null!;
    private Node3D? _originalArtRoot;
    private ReflectionProbe? _interiorReflectionProbe;
    private string _reflectedInteriorId = "";

    public bool EnvironmentReady { get; private set; }
    public string EnvironmentLoadFailure { get; private set; } = "";
    public string ActiveRegionId => _region?.Id ?? "";

    public static InteriorReflectionProbeProfile GetInteriorReflectionProbeProfile(
        WorldInteriorDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        bool isMultiFloorDungeon =
            WorldDungeonCatalog.TryGetByInterior(definition.Id, out _);
        float roomHeight = isMultiFloorDungeon ? 15.0f : 6.4f;
        return new InteriorReflectionProbeProfile(
            definition.Center + Vector3.Up * (roomHeight * .5f),
            new Vector3(17.4f, roomHeight, 15.4f));
    }

    /// <summary>
    /// Reuses one mobile ReflectionProbe for the single active interior. It is
    /// hidden outdoors and captures once after moving into a room; it never
    /// runs an every-frame cubemap update on Android.
    /// </summary>
    public void SetActiveInteriorReflectionProbe(string interiorId)
    {
        if (string.IsNullOrWhiteSpace(interiorId) ||
            !WorldInteriorCatalog.TryGet(interiorId, out WorldInteriorDefinition definition) ||
            _region is null || definition.RegionId != _region.Id ||
            !_compositionComplete)
        {
            if (_interiorReflectionProbe is not null &&
                GodotObject.IsInstanceValid(_interiorReflectionProbe))
                _interiorReflectionProbe.Visible = false;
            _reflectedInteriorId = "";
            return;
        }

        InteriorReflectionProbeProfile profile =
            GetInteriorReflectionProbeProfile(definition);
        if (_interiorReflectionProbe is null ||
            !GodotObject.IsInstanceValid(_interiorReflectionProbe))
        {
            _interiorReflectionProbe = new ReflectionProbe
            {
                Name = "ActiveInteriorReflectionProbe",
                Visible = false
            };
            AddChild(_interiorReflectionProbe);
        }

        ReflectionProbe probe = _interiorReflectionProbe;
        probe.Visible = false;
        probe.Position = ToLocal(profile.Center);
        probe.Set("size", profile.Size);
        probe.Set("update_mode", 0); // UPDATE_ONCE
        probe.Set("interior", true);
        probe.Set("box_projection", true);
        probe.Set("enable_shadows", false);
        probe.Set("ambient_mode", 2); // AMBIENT_COLOR
        probe.Set("ambient_color", _region.AmbientColor);
        probe.Set("ambient_color_energy", .58f);
        probe.Set("intensity", .84f);
        probe.Set("mesh_lod_threshold", 2.0f);
        probe.Visible = true;

        _reflectedInteriorId = interiorId;
        GD.Print($"[EOTR][REFLECTION] Active interior probe moved to '{interiorId}' " +
            $"at {profile.Center} with {profile.Size}; update=once, shadows=off.");
    }


    public void ConfigureRegion(string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException("Region must be configured before the scene enters the tree.");

        _configuredRegionId = GameCatalog.NormalizeRegionId(regionId);
    }

    public override void _Ready()
    {
        string requestedRegion = string.IsNullOrWhiteSpace(_configuredRegionId)
            ? GameState.Instance.CurrentRegion
            : _configuredRegionId;

        _region = GameCatalog.GetRegion(requestedRegion);
        if (!RegionSceneCatalog.TryGetArtScenePath(_region.Id, out _pendingArtScenePath) ||
            !RegionSceneCatalog.HasOriginalAssets(_region.Id))
        {
            Fail($"Original region FBX batch or derived Godot scene is incomplete for '{_region.Id}'.");
            return;
        }

        CreateRegionEnvironment();
        if (!string.IsNullOrEmpty(EnvironmentLoadFailure))
            return;

        Error request = ResourceLoader.LoadThreadedRequest(
            _pendingArtScenePath, "PackedScene", useSubThreads: false);
        if (request != Error.Ok)
        {
            Fail($"Could not queue threaded load for authored region art '{_pendingArtScenePath}': {request}");
            return;
        }

        _importRequestStarted = true;
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (!_importRequestStarted || _compositionComplete ||
            !string.IsNullOrEmpty(EnvironmentLoadFailure))
            return;

        ResourceLoader.ThreadLoadStatus status =
            ResourceLoader.LoadThreadedGetStatus(_pendingArtScenePath);

        switch ((int)status)
        {
            case ThreadLoadInProgress:
                return;
            case ThreadLoadLoaded:
                CompleteOriginalArtLoad();
                return;
            case ThreadLoadFailed:
            default:
                Fail($"Godot failed to load original art scene '{_pendingArtScenePath}'.");
                return;
        }
    }

    private void CompleteOriginalArtLoad()
    {
        PackedScene? packed = ResourceLoader.LoadThreadedGet(_pendingArtScenePath) as PackedScene;
        if (packed is null)
        {
            Fail("The threaded region resource did not resolve to a PackedScene.");
            return;
        }

        Node? instance = packed.Instantiate();
        if (instance is not Node3D artRoot)
        {
            instance?.QueueFree();
            Fail($"The authored art scene for '{_region.Id}' must have a Node3D root.");
            return;
        }

        int geometryCount = FindDescendants<GeometryInstance3D>(artRoot).Count();
        int collisionShapeCount = FindDescendants<CollisionShape3D>(artRoot)
            .Count(shape => shape.Shape is not null && !shape.Disabled);
        int staticBodyCount = FindDescendants<StaticBody3D>(artRoot).Count();

        if (geometryCount < 4 || collisionShapeCount <= 0 || staticBodyCount <= 0)
        {
            artRoot.QueueFree();
            Fail($"Authored region '{_region.Id}' failed geometry/collision validation: " +
                $"geometry={geometryCount}, staticBodies={staticBodyCount}, collisionShapes={collisionShapeCount}.");
            return;
        }

        artRoot.Name = "OriginalRegionArt";
        AddChild(artRoot);
        _originalArtRoot = artRoot;

        try
        {
            MobilePbrMaterialFactory.ApplicationSummary materialSummary =
                MobilePbrMaterialFactory.ApplyToRegion(_region.Id, artRoot);
            if (materialSummary.AppliedSurfaces <= 0)
            {
                Fail($"No imported Blender material surfaces accepted the mobile PBR library for '{_region.Id}'.");
                return;
            }

            GD.Print($"[EOTR][MATERIALS] {_region.Id}: " +
                $"{materialSummary.AppliedSurfaces}/{materialSummary.Surfaces} surfaces upgraded; " +
                $"terrain={materialSummary.TerrainSurfaces}, stone={materialSummary.StoneSurfaces}, " +
                $"wood={materialSummary.WoodSurfaces}, metal={materialSummary.MetalSurfaces}, " +
                $"crystal={materialSummary.CrystalSurfaces}, foliage={materialSummary.FoliageSurfaces}, " +
                $"water={materialSummary.WaterSurfaces}, " +
                $"excludedPhysicsMeshes={materialSummary.ExcludedCollisionMeshes}, " +
                $"unassignedVisibleSurfaces={materialSummary.UnassignedSurfaces}.");
        }
        catch (Exception exception)
        {
            Fail($"Mobile PBR material integration failed for '{_region.Id}': {exception.Message}");
            return;
        }

        IReadOnlyList<ShaderMaterial> foliageMaterials =
            MobilePbrMaterialFactory.CollectFoliageMaterials(artRoot);
        if (foliageMaterials.Count > 0)
        {
            var foliageInteraction = new FoliageInteractionController
            {
                Name = "FoliageInteractionController"
            };
            foliageInteraction.Configure(
                foliageMaterials,
                GameState.Instance.PlayerPosition,
                WorldService.Instance.CurrentWeather);
            AddChild(foliageInteraction);
            GD.Print($"[EOTR][FOLIAGE] {_region.Id}: " +
                $"{foliageMaterials.Count} shared foliage materials have wind and player proximity bending.");
        }

        ApplyRuntimeLodScale(artRoot, Math.Clamp(GameState.Instance.LodDetailScale, .65f, 1.5f));
        CreateAuthoredSpawnPoint();
        CreateAuthoredMapInteractions();

        if (!RegionSettlementServiceComposer.ValidateCatalog(out string settlementCatalogueFailure))
        {
            Fail("Settlement service catalogue is invalid: " + settlementCatalogueFailure);
            return;
        }
        int settlementServices = RegionSettlementServiceComposer.Compose(this, _region.Id);
        if (settlementServices != 6)
        {
            Fail($"Region '{_region.Id}' must connect all six original settlement buildings; composed {settlementServices}.");
            return;
        }

        if (!WorldInteriorActivityCatalog.Validate(out string activityFailure))
        {
            Fail("Interior gameplay activity catalogue is invalid: " + activityFailure);
            return;
        }
        int interiorActivities = WorldInteriorActivityComposer.Compose(this, _region.Id);
        if (interiorActivities <= 0)
        {
            Fail($"Region '{_region.Id}' has no authored interior gameplay activities.");
            return;
        }
        GD.Print($"[EOTR][WORLD] Region '{_region.Id}' composed {interiorActivities} persistent interior activities.");

        int dungeonObjectives = WorldDungeonComposer.Compose(this, _region.Id);
        if (dungeonObjectives < 0)
        {
            Fail($"Dungeon progression could not be composed for '{_region.Id}'.");
            return;
        }

        if (dungeonObjectives > 0)
            GD.Print($"[EOTR][WORLD] Region '{_region.Id}' composed {dungeonObjectives} multi-floor dungeon objectives.");

        if (!RegionPopulationCatalog.HasCompleteOriginalPopulation(_region.Id, out string[] missingActors))
        {
            Fail($"Original actor scenes are incomplete for '{_region.Id}': {string.Join(", ", missingActors)}.");
            return;
        }

        if (!CreateOriginalRegionPopulation(out string populationFailure))
        {
            Fail(populationFailure);
            return;
        }

        var encounterDirector = new RegionalEncounterDirector
        {
            Name = "RegionalEncounterDirector"
        };
        encounterDirector.ConfigureRegion(_region.Id);
        AddChild(encounterDirector);

        var crisisDirector = new RegionalCrisisDirector
        {
            Name = "RegionalCrisisDirector"
        };
        crisisDirector.ConfigureRegion(_region.Id);
        AddChild(crisisDirector);

        if (_region.Id == "drowned_mire")
        {
            var shorelineDirector = new TideboundShoreDirector
            {
                Name = "TideboundShoreDirector"
            };
            AddChild(shorelineDirector);
        }

        if (_region.Id == "hollow_citadel")
        {
            var convergenceDirector = new RiftConvergenceDirector
            {
                Name = "RiftConvergenceDirector"
            };
            AddChild(convergenceDirector);
        }

        _compositionComplete = true;
        EnvironmentReady = true;
        SetProcess(false);

        // Restore the room capture when a save was made while inside an interior.
        SetActiveInteriorReflectionProbe(WorldPersistentState.Instance.ActiveInteriorId);

        GD.Print($"[EOTR][WORLD] Region '{_region.Id}' is ready from original art: " +
            $"geometry={geometryCount}, staticBodies={staticBodyCount}, collisionShapes={collisionShapeCount}.");
    }

    private bool CreateOriginalRegionPopulation(out string failure)
    {
        if (!RegionPopulationComposer.TryCompose(
            this, _region, out RegionPopulationSummary population, out failure))
            return false;

        GD.Print($"[EOTR][WORLD] Original population spawned for '{_region.Id}': " +
            $"{population.Enemies} enemies, {population.Bosses} active boss, " +
            $"{population.Npcs} NPCs and {population.Shopkeepers} shopkeepers.");
        return true;
    }

    private void CreateRegionEnvironment()
    {
        Shader? skyShader = GD.Load<Shader>("res://Shaders/Mobile/regional_sky.gdshader");
        if (skyShader is null)
        {
            Fail("The authored Android regional sky shader could not be loaded.");
            return;
        }

        var skyMaterial = new ShaderMaterial { Shader = skyShader };
        skyMaterial.SetShaderParameter("day_zenith", ToVector3(_region.AmbientColor.Lightened(.30f)));
        skyMaterial.SetShaderParameter("day_horizon", ToVector3(_region.FogColor.Lightened(.18f)));
        skyMaterial.SetShaderParameter("night_zenith", ToVector3(_region.FogColor.Darkened(.70f)));
        skyMaterial.SetShaderParameter("night_horizon", ToVector3(_region.FogColor.Darkened(.45f)));
        skyMaterial.SetShaderParameter("cloud_tint", ToVector3(_region.FogColor.Lightened(.12f)));
        skyMaterial.SetShaderParameter("sun_color", new Vector3(1.0f, .75f, .50f));
        skyMaterial.SetShaderParameter("sun_direction", new Vector3(.0f, .45f, .89f).Normalized());
        skyMaterial.SetShaderParameter("day_factor", 1.0f);
        skyMaterial.SetShaderParameter("sun_strength", 1.0f);
        skyMaterial.SetShaderParameter("cloud_coverage", .72f);
        skyMaterial.SetShaderParameter("cloud_opacity", .52f);
        skyMaterial.SetShaderParameter("cloud_scale", 2.25f);
        skyMaterial.SetShaderParameter("wind_offset", Vector2.Zero);

        var sky = new Sky { SkyMaterial = skyMaterial };
        // Custom uniforms select Godot's automatic incremental radiance update mode.
        // The sky contains no TIME/POSITION dependency, avoiding a cubemap rebuild each frame.
        var colorLut = MobileColorLutFactory.CreateForRegion(_region.Id);
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = _region.AmbientColor,
            AmbientLightEnergy = .72f,
            FogEnabled = true,
            FogLightColor = _region.FogColor,
            FogDensity = _region.FogDensity,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapWhite = 2.0f,
            GlowEnabled = true,
            GlowIntensity = 1.25f,
            GlowStrength = 1.15f,
            GlowHdrThreshold = .90f,
            GlowBloom = .035f,
            AdjustmentEnabled = true,
            AdjustmentColorCorrection = colorLut,
            AdjustmentContrast = 1.01f,
            AdjustmentSaturation = 1.0f
        };
        // The Mobile renderer has a lower HDR range. Keep the glow restrained and
        // only enable the two middle blur levels to reduce unnecessary fill-rate work.
        environment.Set("glow_levels/1", 0.0f);
        environment.Set("glow_levels/2", .24f);
        environment.Set("glow_levels/3", .08f);
        environment.Set("glow_levels/4", 0.0f);
        environment.Set("glow_levels/5", 0.0f);
        environment.Set("glow_levels/6", 0.0f);
        environment.Set("glow_levels/7", 0.0f);

        var worldEnvironment = new WorldEnvironment { Environment = environment };
        worldEnvironment.AddToGroup("world_environment");
        AddChild(worldEnvironment);

        var sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-47, -28, 0),
            LightEnergy = 1.05f,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowMaxDistance = 38f,
            DirectionalShadowFadeStart = .78f,
            DirectionalShadowSplit1 = .18f,
            DirectionalShadowPancakeSize = 20f,
            ShadowBias = .035f,
            ShadowNormalBias = 1.35f
        };
        sun.AddToGroup("world_sun");
        AddChild(sun);

        // These systems are created inside the candidate region before it becomes
        // active, so weather/sky and particle budgets are ready at the same commit.
        AddChild(new WorldAtmosphere { Name = "WorldAtmosphere" });
        AddChild(new RegionalWeatherFx { Name = "RegionalWeatherFx" });

        MobilePerformanceProfile.Instance.Apply();
    }

    private static Vector3 ToVector3(Color color) => new(color.R, color.G, color.B);

    private void CreateAuthoredSpawnPoint()
    {
        Vector3 position = _region.Id switch
        {
            "verdant_reach" => new Vector3(0, 1, 0),
            // Blender FBX export maps source (X, Y, Z-up) to Godot (X, Y-up, Z).
            // The source spawn (-18, -18, height) therefore becomes (-18, height, +18).
            "ember_scar" => new Vector3(-18, .7f, 18),
            "frostveil" => new Vector3(-18, .7f, 17),
            "drowned_mire" => new Vector3(-18, .55f, 17),
            "hollow_citadel" => new Vector3(-18, .8f, 18),
            _ => new Vector3(0, 1, 0)
        };

        AddChild(new RegionSpawnPoint
        {
            Name = "AuthoredRegionSpawn",
            RegionId = _region.Id,
            Position = position
        });
    }

    private void CreateAuthoredMapInteractions()
    {
        foreach (MapLocationDefinition location in GameCatalog.MapLocations)
        {
            if (location.RegionId != _region.Id)
                continue;

            var trigger = new WorldLocationTrigger
            {
                Name = "Discover_" + location.Id.Replace('.', '_'),
                LocationId = location.Id,
                Position = location.MarkerPosition
            };
            trigger.AddChild(new CollisionShape3D
            {
                Name = "DiscoveryRadius",
                Shape = new SphereShape3D
                {
                    Radius = location.Kind is MapLocationKind.Boss or MapLocationKind.Dungeon ? 4.5f : 2.8f
                }
            });
            AddChild(trigger);

            if (location.Kind == MapLocationKind.Shrine)
            {
                var shrine = new WorldInteractable
                {
                    Name = "Shrine_" + location.Id.Replace('.', '_'),
                    Kind = WorldInteractable.InteractableKind.Shrine,
                    Identifier = location.Id,
                    Position = location.TravelPosition,
                    CollisionLayer = 1,
                    CollisionMask = 1
                };
                shrine.AddChild(new CollisionShape3D
                {
                    Name = "InteractionShape",
                    Shape = new BoxShape3D { Size = new Vector3(2.2f, 2.4f, 2.2f) }
                });
                AddChild(shrine);
            }

            if (WorldInteriorCatalog.TryGetByLocation(location.Id, out WorldInteriorDefinition interior))
            {
                var entryPortal = new WorldInteriorPortal
                {
                    Name = "InteriorEntry_" + location.Id.Replace('.', '_'),
                    InteriorId = interior.Id,
                    IsExitPortal = false,
                    Position = location.TravelPosition
                };
                entryPortal.AddChild(new CollisionShape3D
                {
                    Name = "InteriorEntryInteractionShape",
                    Shape = new BoxShape3D { Size = new Vector3(2.0f, 2.4f, 2.0f) }
                });
                AddChild(entryPortal);

                var exitPortal = new WorldInteriorPortal
                {
                    Name = "InteriorExit_" + location.Id.Replace('.', '_'),
                    InteriorId = interior.Id,
                    IsExitPortal = true,
                    Position = interior.ExitPortalPosition
                };
                exitPortal.AddChild(new CollisionShape3D
                {
                    Name = "InteriorExitInteractionShape",
                    Shape = new BoxShape3D { Size = new Vector3(2.2f, 2.4f, 1.8f) }
                });
                AddChild(exitPortal);
            }
        }
    }

    private static void ApplyRuntimeLodScale(Node root, float detailScale)
    {
        foreach (GeometryInstance3D geometry in FindDescendants<GeometryInstance3D>(root))
        {
            float begin = geometry.VisibilityRangeBegin;
            float end = geometry.VisibilityRangeEnd;
            if (begin > 0)
                geometry.VisibilityRangeBegin = begin * detailScale;
            if (end > 0)
                geometry.VisibilityRangeEnd = end * detailScale;
        }
    }

    private void Fail(string reason)
    {
        EnvironmentLoadFailure = reason;
        EnvironmentReady = false;
        SetProcess(false);
        GD.PushError("[EOTR][WORLD] Region composition failed: " + reason);
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;

        foreach (Node child in root.GetChildren())
        {
            foreach (T nested in FindDescendants<T>(child))
                yield return nested;
        }
    }
}
