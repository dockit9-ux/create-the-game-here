using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Builds the authored Verdant Reach region from the preserved Blender FBX batch.
/// All four imported source resources are requested through threaded loading; no
/// substitute terrain, foliage, encounters or placeholder art is generated.
/// </summary>
public partial class WorldBuilder : Node3D, IWorldRegionScene
{
    private const int ThreadLoadInProgress = 1;
    private const int ThreadLoadFailed = 2;
    private const int ThreadLoadLoaded = 3;

    private const string EnvironmentLod0 =
        "res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx";
    private const string EnvironmentLod1 =
        "res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD1.fbx";
    private const string EnvironmentLod2 =
        "res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD2.fbx";
    private const string TerrainCollision =
        "res://art/verdant_reach/EOTR_VerdantReach_TerrainCollision.fbx";

    private static readonly string[] RequiredSourceAssets =
        [EnvironmentLod0, EnvironmentLod1, EnvironmentLod2, TerrainCollision];

    private readonly Dictionary<string, PackedScene> _loadedSourceScenes = new();
    private RegionDefinition _region = null!;
    private string _configuredRegionId = "";
    private bool _importRequestsStarted;
    private bool _compositionComplete;

    public bool EnvironmentReady { get; private set; }
    public string EnvironmentLoadFailure { get; private set; } = "";

    public void ConfigureRegion(string regionId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException("Region must be configured before the scene enters the tree.");

        _configuredRegionId = GameCatalog.NormalizeRegionId(regionId);
    }

    public override void _Ready()
    {
        string regionId = string.IsNullOrWhiteSpace(_configuredRegionId)
            ? GameState.Instance.CurrentRegion
            : _configuredRegionId;
        _region = GameCatalog.GetRegion(regionId);
        if (_region.Id != "verdant_reach")
        {
            Fail($"No original authored environment is present for region '{_region.Id}'.");
            return;
        }

        foreach (string path in RequiredSourceAssets)
        {
            if (!ResourceLoader.Exists(path))
            {
                Fail($"Required original Blender/FBX source is missing: {path}");
                return;
            }
        }

        CreateRegionEnvironment();
        BeginThreadedSourceImport();
    }

    public override void _Process(double delta)
    {
        if (!_importRequestsStarted || _compositionComplete ||
            !string.IsNullOrEmpty(EnvironmentLoadFailure))
            return;

        foreach (string path in RequiredSourceAssets)
        {
            if (_loadedSourceScenes.ContainsKey(path))
                continue;

            ResourceLoader.ThreadLoadStatus status =
                ResourceLoader.LoadThreadedGetStatus(path);

            switch ((int)status)
            {
                case ThreadLoadInProgress:
                    return;

                case ThreadLoadLoaded:
                    if (ResourceLoader.LoadThreadedGet(path) is not PackedScene packed)
                    {
                        Fail($"Imported original source did not resolve to a PackedScene: {path}");
                        return;
                    }
                    _loadedSourceScenes[path] = packed;
                    break;

                case ThreadLoadFailed:
                default:
                    Fail($"Godot failed to import/load original source asset: {path}");
                    return;
            }
        }

        if (_loadedSourceScenes.Count != RequiredSourceAssets.Length)
            return;

        ComposeOriginalRegion();
    }

    private void BeginThreadedSourceImport()
    {
        foreach (string path in RequiredSourceAssets)
        {
            Error request = ResourceLoader.LoadThreadedRequest(
                path, "PackedScene", useSubThreads: false);

            if (request != Error.Ok)
            {
                Fail($"Could not queue threaded import for '{path}': {request}");
                return;
            }
        }

        _importRequestsStarted = true;
        SetProcess(true);
    }

    private void ComposeOriginalRegion()
    {
        if (_compositionComplete) return;

        float detailScale = Math.Clamp(GameState.Instance.LodDetailScale, .65f, 1.5f);
        AddOriginalLod(_loadedSourceScenes[EnvironmentLod0], 0, 42 * detailScale);
        AddOriginalLod(_loadedSourceScenes[EnvironmentLod1], 42 * detailScale, 90 * detailScale);
        AddOriginalLod(_loadedSourceScenes[EnvironmentLod2], 90 * detailScale, 190 * detailScale);

        if (!ImportOriginalTerrainCollision(_loadedSourceScenes[TerrainCollision]))
        {
            Fail("Original Verdant Reach terrain collision contains no usable mesh collider.");
            return;
        }

        CreateOriginalWorldInteractions();
        CreateDiscoveryTriggers();
        SpawnRegionalEncounters();

        _compositionComplete = true;
        EnvironmentReady = true;
        SetProcess(false);
        GD.Print("[EOTR] Original Verdant Reach environment, LODs and terrain collision are ready.");
    }

    private void CreateRegionEnvironment()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = _region.FogColor.Darkened(.28f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = _region.AmbientColor,
            AmbientLightEnergy = .72f,
            FogEnabled = true,
            FogLightColor = _region.FogColor,
            FogDensity = _region.FogDensity,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        var worldEnvironment = new WorldEnvironment { Environment = environment };
        worldEnvironment.AddToGroup("world_environment");
        AddChild(worldEnvironment);

        var sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-47, -28, 0),
            LightEnergy = 1.05f,
            ShadowEnabled = true
        };
        sun.AddToGroup("world_sun");
        AddChild(sun);

        MobilePerformanceProfile.Instance.Apply();
    }

    private void AddOriginalLod(PackedScene packed, float rangeBegin, float rangeEnd)
    {
        Node3D model = packed.Instantiate<Node3D>();
        model.Name = $"OriginalRegionLOD_{(int)rangeBegin}";
        AddChild(model);
        SetVisibilityRange(model, rangeBegin, rangeEnd);
    }

    private static void SetVisibilityRange(Node node, float rangeBegin, float rangeEnd)
    {
        if (node is GeometryInstance3D geometry)
        {
            geometry.VisibilityRangeBegin = rangeBegin;
            geometry.VisibilityRangeEnd = rangeEnd;
        }

        foreach (Node child in node.GetChildren())
            SetVisibilityRange(child, rangeBegin, rangeEnd);
    }

    private bool ImportOriginalTerrainCollision(PackedScene packed)
    {
        Node3D collisionRoot = packed.Instantiate<Node3D>();
        collisionRoot.Name = "OriginalTerrainCollision";
        AddChild(collisionRoot);

        int generated = CreateOriginalTrimeshColliders(collisionRoot);
        if (generated <= 0)
        {
            collisionRoot.QueueFree();
            return false;
        }

        collisionRoot.Visible = false;
        return true;
    }

    private static int CreateOriginalTrimeshColliders(Node node)
    {
        int count = 0;
        if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            if (!meshInstance.HasMeta("eotr_collision_generated"))
                meshInstance.CreateTrimeshCollision();
            meshInstance.Visible = false;
            count++;
        }

        foreach (Node child in node.GetChildren())
            count += CreateOriginalTrimeshColliders(child);

        return count;
    }

    private void CreateOriginalWorldInteractions()
    {
        // Only the original Forest Shrine is in the verified art batch. Other
        // landmarks remain absent until their source scene/art is available.
        AddInteractable("ForestShrine", new Vector3(-2.4f, .3f, 1),
            WorldInteractable.InteractableKind.Shrine, "loc.verdant.shrine");
    }

    private void AddInteractable(string nodeName, Vector3 position,
        WorldInteractable.InteractableKind kind, string identifier,
        string itemId = "item.healing_herb", int quantity = 1, int currency = 0,
        string linkedBridgePath = "")
    {
        var interactable = new WorldInteractable
        {
            Name = nodeName,
            Position = position,
            Kind = kind,
            Identifier = identifier,
            ItemId = itemId,
            ItemQuantity = quantity,
            CurrencyReward = currency,
            LinkedBridgePath = new NodePath(linkedBridgePath),
            CollisionLayer = 1,
            CollisionMask = 1
        };
        interactable.AddChild(new CollisionShape3D
        {
            Name = "CollisionShape3D",
            Shape = new BoxShape3D { Size = new Vector3(1.5f, 1.4f, 1.5f) }
        });
        AddChild(interactable);
    }

    private void CreateDiscoveryTriggers()
    {
        foreach (MapLocationDefinition location in GameCatalog.MapLocations)
        {
            if (location.RegionId != _region.Id || location.Id != "loc.verdant.bridge")
                continue;

            var trigger = new WorldLocationTrigger
            {
                Name = "Discover_" + location.Id.Replace('.', '_'),
                LocationId = location.Id,
                Position = location.MarkerPosition
            };
            trigger.AddChild(new CollisionShape3D
            {
                Shape = new SphereShape3D { Radius = 2.8f }
            });
            AddChild(trigger);
        }
    }

    private void SpawnRegionalEncounters()
    {
        // The verified art batch does not contain production enemy/boss models.
        // Combat actors remain disabled until those original assets are supplied.
        if (!ResourceLoader.Exists("res://art/enemies/verdant_riftling.fbx"))
            GD.PushWarning("Original Verdant Reach enemy art is missing; encounter remains gated.");

        if (!ResourceLoader.Exists("res://art/bosses/verdant_guardian.fbx"))
            GD.PushWarning("Original Verdant Guardian art is missing; boss encounter remains gated.");
    }

    private void Fail(string reason)
    {
        EnvironmentLoadFailure = reason;
        EnvironmentReady = false;
        SetProcess(false);
        GD.PushError("[EOTR] Region composition failed: " + reason);
    }
}
