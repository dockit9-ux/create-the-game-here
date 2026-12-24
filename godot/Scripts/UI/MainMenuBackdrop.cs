using Godot;
using System;
using System.Threading.Tasks;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.UI;

/// <summary>
/// Cinematic main-menu stage built around the preserved Blender-authored Verdant Reach
/// and original Rift Awakening hero. The scene adds a slow camera move, filmic lighting,
/// atmospheric fog, a bounded GPU mote layer and five ancient-source lights; it never
/// replaces original environment or character geometry with placeholder assets.
/// </summary>
public partial class MainMenuBackdrop : Node3D
{
    private const string RegionAsset =
        "res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx";
    private const string HeroAsset =
        "res://art/characters/EOTR_Hero_RiftAwakening.fbx";

    private Node3D? _cameraRig;
    private Camera3D? _camera;
    private Node3D? _hero;
    private double _elapsed;

    public static bool HasCinematicMenuAssets() =>
        ResourceLoader.Exists(RegionAsset) &&
        ResourceLoader.Exists(HeroAsset);

    public override void _Ready()
    {
        BuildFilmicEnvironment();
        BuildCameraChoreography();
        BuildOriginalWorldAndHero();
        BuildAncientSourceLights();
        BuildAmbientMotes();

        // Warm the first frequently-used combat effect before gameplay so its initial
        // surface pipeline is encountered during the menu/loading phase rather than the first fight.
        _ = WarmFirstCombatEffectAsync();
    }

    private void BuildFilmicEnvironment()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(.008f, .018f, .052f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(.36f, .52f, .72f),
            AmbientLightEnergy = .86f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            FogEnabled = true,
            FogLightColor = new Color(.10f, .20f, .32f),
            FogDensity = .009f,
            GlowEnabled = true,
            GlowIntensity = .42f,
            GlowStrength = .7f
        };
        AddChild(new WorldEnvironment { Environment = environment });

        AddChild(new DirectionalLight3D
        {
            Name = "MenuMoonlight",
            RotationDegrees = new Vector3(-34, -28, 0),
            LightColor = new Color(.63f, .78f, 1f),
            LightEnergy = 1.18f,
            ShadowEnabled = false
        });

        AddChild(new OmniLight3D
        {
            Name = "HeroRimLight",
            Position = new Vector3(2.6f, 3.5f, -.4f),
            LightColor = new Color(.10f, .54f, 1f),
            LightEnergy = 2.3f,
            OmniRange = 9f,
            ShadowEnabled = false
        });

        AddChild(new OmniLight3D
        {
            Name = "ForestWarmBounce",
            Position = new Vector3(-4.8f, 2.1f, -5f),
            LightColor = new Color(.20f, .84f, .58f),
            LightEnergy = .92f,
            OmniRange = 11f,
            ShadowEnabled = false
        });
    }

    private void BuildCameraChoreography()
    {
        _cameraRig = new Node3D { Name = "MainMenuCinematicCameraRig" };
        AddChild(_cameraRig);

        _camera = new Camera3D
        {
            Name = "MainMenuCamera",
            Position = new Vector3(0f, 3.25f, 14.2f),
            Fov = 47f,
            Current = true
        };
        _cameraRig.AddChild(_camera);
        _camera.LookAt(new Vector3(1.1f, 2.05f, -9.2f));

        Tween movement = CreateTween().SetLoops();
        movement.SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        movement.TweenProperty(_cameraRig, new NodePath("rotation:y"), -.085f, 8.5f);
        movement.TweenProperty(_cameraRig, new NodePath("rotation:y"), .085f, 8.5f);
        movement.TweenProperty(_cameraRig, new NodePath("rotation:y"), 0f, 8.5f);

        Tween breathing = CreateTween().SetLoops();
        breathing.SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        breathing.TweenProperty(_camera!, new NodePath("position:y"), 3.48f, 5f);
        breathing.TweenProperty(_camera!, new NodePath("position:y"), 3.18f, 5f);
    }

    private void BuildOriginalWorldAndHero()
    {
        AddOriginalModel(
            RegionAsset,
            "OriginalVerdantReachMenuEnvironment",
            new Vector3(0, -.4f, -14),
            new Vector3(.62f, .62f, .62f));

        _hero = AddOriginalModel(
            HeroAsset,
            "OriginalRiftAwakeningHero",
            new Vector3(3.65f, 0, -2.1f),
            new Vector3(1.08f, 1.08f, 1.08f));

        if (_hero is not null)
        {
            var animationDriver = new EchoesOfTheRift.Actors.HeroAnimationDriver
            {
                Name = "MenuHeroAnimationDriver"
            };
            AddChild(animationDriver);
            animationDriver.BindOriginalHero(_hero);
            animationDriver.PlayLocomotionClip("Idle", "idle", "RESET");
        }
    }

    private void BuildAncientSourceLights()
    {
        Color[] sourceColors =
        [
            new Color(.20f, .88f, .49f),
            new Color(1f, .34f, .10f),
            new Color(.28f, .66f, 1f),
            new Color(.12f, .80f, .73f),
            new Color(.74f, .34f, 1f)
        ];

        for (int i = 0; i < sourceColors.Length; i++)
        {
            float angle = Mathf.Tau * i / sourceColors.Length;
            Vector3 position = new(
                Mathf.Cos(angle) * 6.6f,
                1.45f + Mathf.Sin(angle * 2f) * .55f,
                -8.2f + Mathf.Sin(angle) * 2.4f);

            var material = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(
                    sourceColors[i].R, sourceColors[i].G, sourceColors[i].B, .92f),
                EmissionEnabled = true,
                Emission = sourceColors[i],
                EmissionEnergyMultiplier = 2.0f
            };

            AddChild(new MeshInstance3D
            {
                Name = "AncientSourceOrb_" + (i + 1),
                Position = position,
                Mesh = new SphereMesh
                {
                    Radius = .18f,
                    Height = .36f,
                    RadialSegments = 12,
                    Rings = 6,
                    Material = material
                }
            });

            AddChild(new OmniLight3D
            {
                Name = "AncientSourceLight_" + (i + 1),
                Position = position,
                LightColor = sourceColors[i],
                LightEnergy = .62f,
                OmniRange = 4.6f,
                ShadowEnabled = false
            });
        }
    }

    private void BuildAmbientMotes()
    {
        var particleMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoColor = new Color(.48f, .78f, 1f, .54f),
            EmissionEnabled = true,
            Emission = new Color(.28f, .64f, 1f),
            EmissionEnergyMultiplier = .85f
        };

        var processMaterial = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(13f, 5f, 11f),
            Direction = Vector3.Up,
            Spread = 180f,
            Gravity = new Vector3(.02f, .10f, -.015f),
            InitialVelocityMin = .025f,
            InitialVelocityMax = .22f,
            ScaleMin = .018f,
            ScaleMax = .052f,
            Color = new Color(.48f, .78f, 1f, .54f)
        };

        var motes = new GpuParticles3D
        {
            Name = "AetherForestMotes",
            Amount = 54,
            Lifetime = 8f,
            Emitting = true,
            LocalCoords = true,
            ProcessMaterial = processMaterial,
            VisibilityAabb = new Aabb(new Vector3(-15, -7, -13), new Vector3(30, 14, 26)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            DrawPass1 = new SphereMesh
            {
                Radius = .055f,
                Height = .11f,
                RadialSegments = 6,
                Rings = 3,
                Material = particleMaterial
            }
        };
        AddChild(motes);
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        if (_hero is null || !GodotObject.IsInstanceValid(_hero))
            return;

        // Small secondary motion gives the idle hero a living, breathing menu presence.
        _hero.Position = new Vector3(
            3.65f,
            Mathf.Sin((float)_elapsed * .72f) * .035f,
            -2.1f);
    }

    private async Task WarmFirstCombatEffectAsync()
    {
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            PackedScene? projectileScene = GD.Load<PackedScene>(
                "res://scenes/effects/energy_projectile.tscn");
            if (projectileScene is null || RuntimeObjectPool.Instance is null)
                return;

            await RuntimeObjectPool.Instance.WarmSceneAsync<
                EchoesOfTheRift.Actors.EnergyProjectile>(
                    "res://scenes/effects/energy_projectile.tscn",
                    projectileScene,
                    this);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[EOTR] Combat pipeline warm-up skipped: {exception.Message}");
        }
    }

    private Node3D? AddOriginalModel(
        string path, string nodeName, Vector3 position, Vector3 scale)
    {
        if (!ResourceLoader.Exists(path))
        {
            GD.PushError($"Original menu asset is unavailable: {path}");
            return null;
        }

        PackedScene? packed = ResourceLoader.Load<PackedScene>(
            path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep);
        if (packed is null)
        {
            GD.PushError($"Original menu asset could not be imported as a scene: {path}");
            return null;
        }

        Node? instance = packed.Instantiate();
        if (instance is not Node3D model)
        {
            instance?.QueueFree();
            GD.PushError($"Original menu asset must have a Node3D root: {path}");
            return null;
        }

        model.Name = nodeName;
        model.Position = position;
        model.Scale = scale;
        AddChild(model);
        return model;
    }
}
