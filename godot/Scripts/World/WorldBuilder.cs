using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public partial class WorldBuilder : Node3D
{
    private readonly Dictionary<string, StandardMaterial3D> _materials = new();
    private RegionDefinition _region = null!;

    public override void _Ready()
    {
        _region = GameCatalog.GetRegion(GameState.Instance.CurrentRegion);
        CreateLighting();
        CreateGround();
        ImportOriginalRegionAssets();
        CreateBlockoutLandmarks();
        CreateInteractables();
        SpawnEncounters();
    }

    private void CreateLighting()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = SkyColor(),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(.60f, .68f, .74f),
            AmbientLightEnergy = .65f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        AddChild(new WorldEnvironment { Environment = environment });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-48, -28, 0),
            LightEnergy = 1.1f,
            ShadowEnabled = false
        });
    }

    private void CreateGround()
    {
        var body = new StaticBody3D { Name = "RegionGround", CollisionLayer = 1, CollisionMask = 1 };
        var plane = new PlaneMesh { Size = new Vector2(150, 150) };
        body.AddChild(new MeshInstance3D { Mesh = plane, MaterialOverride = Material(GroundColor()) });
        var collider = new CollisionShape3D
        {
            Position = new Vector3(0, -.52f, 0),
            Shape = new BoxShape3D { Size = new Vector3(150, 1, 150) }
        };
        body.AddChild(collider);
        AddChild(body);
    }

    private void ImportOriginalRegionAssets()
    {
        if (_region.Id != "verdant_reach") return;
        AddOriginalLod("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx", 0, 44);
        AddOriginalLod("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD1.fbx", 44, 90);
        AddOriginalLod("res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD2.fbx", 90, 190);
    }

    private void AddOriginalLod(string path, float rangeBegin, float rangeEnd)
    {
        if (!ResourceLoader.Exists(path)) return;
        var packed = GD.Load<PackedScene>(path);
        if (packed is null) return;
        Node3D model = packed.Instantiate<Node3D>();
        model.Name = $"OriginalRegionLOD_{(int)rangeBegin}";
        AddChild(model);
        SetVisibilityRange(model, rangeBegin, rangeEnd);
    }

    private static void SetVisibilityRange(Node node, float begin, float end)
    {
        if (node is GeometryInstance3D geometry)
        {
            geometry.VisibilityRangeBegin = begin;
            geometry.VisibilityRangeEnd = end;
        }
        foreach (Node child in node.GetChildren())
            SetVisibilityRange(child, begin, end);
    }

    private void CreateBlockoutLandmarks()
    {
        // Only navigation/test blockout. Production meshes are the owner's preserved Blender originals.
        CreateTree(new Vector3(-8, 0, -5), 1.2f);
        CreateTree(new Vector3(-14, 0, 7), .9f);
        CreateTree(new Vector3(12, 0, -9), 1.35f);
        CreateTree(new Vector3(17, 0, 8), 1f);
        CreateRock(new Vector3(-4, .4f, -15), new Vector3(2.2f, 1.1f, 1.5f));
        CreateRock(new Vector3(15, .35f, 17), new Vector3(1.8f, .9f, 1.4f));
        CreateRuin(new Vector3(0, 0, -28));
        CreateWater(new Vector3(27, .05f, -5), new Vector2(28, 12));
        CreatePortal(new Vector3(0, 0, -42));
    }

    private void CreateTree(Vector3 position, float scale)
    {
        var root = new Node3D { Position = position, Scale = Vector3.One * scale };
        AddChild(root);
        var trunkMesh = new CylinderMesh { TopRadius = .24f, BottomRadius = .42f, Height = 3.6f };
        root.AddChild(new MeshInstance3D
        {
            Mesh = trunkMesh, Position = new Vector3(0, 1.8f, 0),
            MaterialOverride = Material(new Color(.20f, .12f, .075f))
        });
        var crown = new SphereMesh { Radius = 1.45f, Height = 2.6f };
        root.AddChild(new MeshInstance3D
        {
            Mesh = crown, Position = new Vector3(0, 3.8f, 0),
            MaterialOverride = Material(new Color(.10f, .30f, .20f))
        });
    }

    private void CreateRock(Vector3 position, Vector3 dimensions)
    {
        AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1, Height = 1.6f },
            Position = position, Scale = dimensions,
            MaterialOverride = Material(new Color(.28f, .31f, .30f))
        });
    }

    private void CreateRuin(Vector3 position)
    {
        for (int i = 0; i < 3; i++)
        {
            float height = i == 1 ? 3.3f : 4.8f;
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(.8f, height, .8f) },
                Position = position + new Vector3((i - 1) * 3, height * .5f, 0),
                MaterialOverride = Material(new Color(.36f, .39f, .35f))
            });
        }
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(6.7f, .8f, 1.2f) },
            Position = position + new Vector3(0, 4.8f, 0),
            MaterialOverride = Material(new Color(.31f, .35f, .32f))
        });
    }

    private void CreateWater(Vector3 position, Vector2 size)
    {
        var waterMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(.08f, .28f, .36f, .78f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = .18f, Metallic = .1f
        };
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = size },
            Position = position, MaterialOverride = waterMaterial
        });
    }

    private void CreatePortal(Vector3 position)
    {
        var portalMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(.08f, .72f, 1),
            EmissionEnabled = true,
            Emission = new Color(.03f, .45f, 1),
            EmissionEnergyMultiplier = 2
        };
        AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 1.65f, OuterRadius = 1.82f },
            Position = position + Vector3.Up * 2.4f,
            Rotation = new Vector3(Mathf.Pi / 2, 0, 0),
            MaterialOverride = portalMaterial
        });
    }

    private void CreateInteractables()
    {
        AddInteractable("AncientShrine", new Vector3(4, .3f, -10), WorldInteractable.InteractableKind.Shrine, "verdant_shrine_01");
        AddInteractable("AncientCache", new Vector3(-5, .3f, 9), WorldInteractable.InteractableKind.Chest, "verdant_cache_01");
        AddInteractable("HerbCluster", new Vector3(9, .3f, 5), WorldInteractable.InteractableKind.Resource, "herb", "herb", 2);
    }

    private void AddInteractable(string nodeName, Vector3 position, WorldInteractable.InteractableKind kind,
        string identifier, string itemId = "herb", int quantity = 2)
    {
        var interactable = new WorldInteractable
        {
            Name = nodeName, Position = position, Kind = kind,
            Identifier = identifier, ItemId = itemId, ItemQuantity = quantity,
            CollisionLayer = 1, CollisionMask = 1
        };
        var cylinder = new CylinderMesh { TopRadius = .65f, BottomRadius = .8f, Height = 1.1f };
        Color tint = kind switch
        {
            WorldInteractable.InteractableKind.Shrine => new Color(.15f, .68f, .85f),
            WorldInteractable.InteractableKind.Chest => new Color(.55f, .35f, .15f),
            _ => new Color(.2f, .58f, .28f)
        };
        interactable.AddChild(new MeshInstance3D { Mesh = cylinder, MaterialOverride = Material(tint) });
        interactable.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.5f, 1.3f, 1.5f) } });
        AddChild(interactable);
    }

    private void SpawnEncounters()
    {
        var enemyScene = GD.Load<PackedScene>("res://scenes/actors/enemy.tscn");
        if (enemyScene is not null)
        {
            string[] ids = ["riftling", "stalker", "brute", "ranger", "wraith"];
            Vector3[] points =
            [
                new(8, .2f, -2), new(-10, .2f, 4), new(12, .2f, -18),
                new(-18, .2f, -12), new(5, .2f, 16)
            ];
            for (int i = 0; i < ids.Length; i++)
            {
                EnemyCharacter enemy = enemyScene.Instantiate<EnemyCharacter>();
                enemy.ArchetypeId = ids[i];
                enemy.Position = points[i];
                AddChild(enemy);
            }
        }
        if (_region.Id == "verdant_reach")
        {
            var bossScene = GD.Load<PackedScene>("res://scenes/actors/boss.tscn");
            if (bossScene is not null)
            {
                BossCharacter boss = bossScene.Instantiate<BossCharacter>();
                boss.Position = new Vector3(0, .2f, -35);
                boss.BossId = "verdant_warden";
                boss.IsBoss = true;
                AddChild(boss);
            }
        }
    }

    private StandardMaterial3D Material(Color color)
    {
        string key = color.ToHtml();
        if (_materials.TryGetValue(key, out StandardMaterial3D? existing)) return existing;
        var material = new StandardMaterial3D { AlbedoColor = color, Roughness = .85f };
        _materials[key] = material;
        return material;
    }

    private Color GroundColor() => _region.Biome switch
    {
        "volcanic" => new Color(.20f, .12f, .10f),
        "snow" => new Color(.62f, .72f, .79f),
        "swamp" => new Color(.16f, .22f, .17f),
        "rift" => new Color(.12f, .11f, .22f),
        _ => new Color(.19f, .28f, .20f)
    };

    private Color SkyColor() => _region.Biome switch
    {
        "volcanic" => new Color(.22f, .08f, .06f),
        "snow" => new Color(.38f, .52f, .67f),
        "swamp" => new Color(.13f, .22f, .19f),
        "rift" => new Color(.07f, .045f, .15f),
        _ => new Color(.19f, .32f, .42f)
    };
}
