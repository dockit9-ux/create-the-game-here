using Godot;

namespace EchoesOfTheRift.UI;

public partial class MainMenuBackdrop : Node3D
{
    public override void _Ready()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(.012f,.025f,.075f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(.38f,.52f,.72f)
        };
        AddChild(new WorldEnvironment { Environment = environment });
        var camera = new Camera3D
        {
            Position = new Vector3(0, 2.6f, 11.5f),
            Fov = 52
        };
        camera.LookAt(new Vector3(0, 2, -5));
        AddChild(camera);
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-38, -25, 0),
            LightEnergy = 1.25f
        });

        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(80, 80) },
            Position = new Vector3(0, -.3f, -6),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(.025f,.055f,.10f), Roughness = 1 }
        });

        var hero = new Node3D { Position = new Vector3(0, .8f, -1.8f) };
        AddChild(hero);
        var armour = new StandardMaterial3D
        {
            AlbedoColor = new Color(.04f,.09f,.16f),
            Metallic = .55f, Roughness = .42f
        };
        hero.AddChild(new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = .36f, Height = 1.8f },
            Position = new Vector3(0,.95f,0), MaterialOverride = armour
        });
        var aura = new StandardMaterial3D
        {
            AlbedoColor = new Color(.02f,.3f,.72f,.15f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            EmissionEnabled = true,
            Emission = new Color(.02f,.18f,.55f),
            EmissionEnergyMultiplier = 1.2f
        };
        hero.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = .95f, Height = 2.4f },
            Position = new Vector3(0,1,0), MaterialOverride = aura
        });

        var gateMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(.08f,.45f,.9f), EmissionEnabled = true,
            Emission = new Color(.02f,.28f,1), EmissionEnergyMultiplier = 3
        };
        AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 2.8f, OuterRadius = 3.12f },
            Position = new Vector3(0,3.3f,-7),
            Rotation = new Vector3(Mathf.Pi/2,0,0), MaterialOverride = gateMaterial
        });
        for (int i = 0; i < 18; i++)
        {
            float angle = i * Mathf.Tau / 18;
            var shardMaterial = new StandardMaterial3D
            {
                AlbedoColor = new Color(.1f,.46f,.9f),
                EmissionEnabled = true,
                Emission = new Color(.03f,.22f,.8f),
                EmissionEnergyMultiplier = 1.2f
            };
            AddChild(new MeshInstance3D
            {
                Mesh = new PrismMesh { Size = new Vector3(.22f,.7f,.22f) },
                Position = new Vector3(Mathf.Cos(angle) * GD.RandRange(4,9),
                    GD.RandRange(.2f,4.6f), -6 + Mathf.Sin(angle) * 5),
                Rotation = new Vector3(GD.Randf(), GD.Randf(), GD.Randf()),
                MaterialOverride = shardMaterial
            });
        }
    }
}
