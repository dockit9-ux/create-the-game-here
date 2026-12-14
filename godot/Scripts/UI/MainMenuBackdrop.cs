using Godot;
using System;
using System.Threading.Tasks;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.UI;

/// <summary>
/// Uses the project's original imported character and Verdant Reach environment as the menu scene.
/// No procedural character, mesh, texture, or visual asset is created here.
/// </summary>
public partial class MainMenuBackdrop : Node3D
{
    public override void _Ready()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(.012f,.025f,.075f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(.38f,.52f,.72f),
            AmbientLightEnergy = .8f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        AddChild(new WorldEnvironment { Environment = environment });

        var camera = new Camera3D
        {
            Position = new Vector3(0, 3.1f, 13.5f),
            Fov = 48
        };
        camera.LookAt(new Vector3(0, 2.1f, -8));
        AddChild(camera);

        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-38, -25, 0),
            LightEnergy = 1.1f,
            ShadowEnabled = false
        });

        AddOriginalModel(
            "res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx",
            "OriginalVerdantReachMenuEnvironment",
            new Vector3(0, -.4f, -14),
            new Vector3(.62f,.62f,.62f),
            false);

        Node3D? hero = AddOriginalModel(
            "res://art/characters/EOTR_Hero_RiftAwakening.fbx",
            "OriginalRiftAwakeningHero",
            new Vector3(0, 0, -1.6f),
            Vector3.One,
            true);

        if (hero is not null)
        {
            var animationDriver = new EchoesOfTheRift.Actors.HeroAnimationDriver
            {
                Name = "MenuHeroAnimationDriver"
            };
            AddChild(animationDriver);
            animationDriver.BindOriginalHero(hero);
        }

        // The hero and original region are already on screen here. Warm the first
        // frequently-used combat effect before gameplay so its initial surface pipeline
        // is encountered during the menu/loading phase rather than the first fight.
        _ = WarmFirstCombatEffectAsync();
    }

    private async Task WarmFirstCombatEffectAsync()
    {
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            PackedScene? projectileScene = GD.Load<PackedScene>("res://scenes/effects/energy_projectile.tscn");
            if (projectileScene is null || RuntimeObjectPool.Instance is null) return;
            await RuntimeObjectPool.Instance.WarmSceneAsync<EchoesOfTheRift.Actors.EnergyProjectile>(
                "res://scenes/effects/energy_projectile.tscn", projectileScene, this);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[EOTR] Combat pipeline warm-up skipped: {exception.Message}");
        }
    }

    private Node3D? AddOriginalModel(
        string path, string nodeName, Vector3 position, Vector3 scale, bool isHero)
    {
        if (!ResourceLoader.Exists(path))
        {
            GD.PushWarning($"Original menu asset is unavailable: {path}");
            return null;
        }

        PackedScene? packed = GD.Load<PackedScene>(path);
        if (packed is null)
        {
            GD.PushWarning($"Original menu asset could not be imported as a scene: {path}");
            return null;
        }

        Node3D model = packed.Instantiate<Node3D>();
        model.Name = nodeName;
        model.Position = position;
        model.Scale = scale;
        AddChild(model);
        return model;
    }
}
