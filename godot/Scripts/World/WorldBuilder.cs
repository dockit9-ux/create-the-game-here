using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

public partial class WorldBuilder : Node3D
{
    private RegionDefinition _region = null!;

    public bool EnvironmentReady { get; private set; }

    public override void _Ready()
    {
        _region = GameCatalog.GetRegion(GameState.Instance.CurrentRegion);
        if (_region.Id != "verdant_reach")
        {
            GD.PushError($"No original authored environment is present for region '{_region.Id}'. Region travel remains locked until its source assets are added.");
            return;
        }
        if (!ResourceLoader.Exists("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx") ||
            !ResourceLoader.Exists("res://art/verdant_reach/EOTR_VerdantReach_TerrainCollision.fbx"))
        {
            GD.PushError("Verdant Reach original LOD0 or terrain collision FBX is missing; refusing to create a substitute world.");
            return;
        }

        CreateRegionEnvironment();
        if (!ImportOriginalTerrainCollision())
        {
            GD.PushError("Godot could not import the original Verdant Reach terrain collision FBX. No placeholder floor will be created.");
            return;
        }
        ImportOriginalRegionLods();
        CreateOriginalWorldInteractions();
        CreateDiscoveryTriggers();
        SpawnRegionalEncounters();
        EnvironmentReady = true;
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

    private void ImportOriginalRegionLods()
    {
        if (_region.Id != "verdant_reach") return;
        float detailScale = Math.Clamp(GameState.Instance.LodDetailScale, .65f, 1.5f);
        AddOriginalLod("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx", 0, 42 * detailScale);
        AddOriginalLod("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD1.fbx", 42 * detailScale, 90 * detailScale);
        AddOriginalLod("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD2.fbx", 90 * detailScale, 190 * detailScale);
    }

    private void AddOriginalLod(string path, float rangeBegin, float rangeEnd)
    {
        if (!ResourceLoader.Exists(path))
        {
            GD.PushWarning($"Original world LOD was not found: {path}");
            return;
        }
        PackedScene? packed = GD.Load<PackedScene>(path);
        if (packed is null)
        {
            GD.PushWarning($"Godot did not import original world LOD as a PackedScene: {path}");
            return;
        }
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

    private bool ImportOriginalTerrainCollision()
    {
        if (_region.Id != "verdant_reach") return false;
        const string path = "res://art/verdant_reach/EOTR_VerdantReach_TerrainCollision.fbx";
        if (!ResourceLoader.Exists(path)) return false;
        PackedScene? packed = GD.Load<PackedScene>(path);
        if (packed is null) return false;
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
        // The original FBX batch contains the Forest Shrine, so only that authored landmark
        // receives an interaction collider. No unmodelled chest, herb, door or lever is spawned.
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
            if (location.RegionId != _region.Id || location.Id != "loc.verdant.bridge") continue;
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
        // Original enemy and boss models are not included in the verified art batch.
        // Their C# AI/combat logic remains ready, but no invisible actors or capsule stand-ins are spawned.
        if (!ResourceLoader.Exists("res://art/enemies/verdant_riftling.fbx"))
            GD.PushWarning("Original enemy art is not present yet; enemy encounters stay disabled rather than using generated placeholders.");
        if (!ResourceLoader.Exists("res://art/bosses/verdant_guardian.fbx"))
            GD.PushWarning("Original Verdant Guardian model is not present yet; boss encounter stays disabled rather than using a capsule.");
    }
}
