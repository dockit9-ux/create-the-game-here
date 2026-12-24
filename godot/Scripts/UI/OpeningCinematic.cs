using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.UI;

/// <summary>
/// Original opening sequence rendered as a real 3D scene in a dedicated SubViewport.
/// It stages the preserved Blender-authored Verdant Reach environment and rigged hero,
/// with a camera push, timed character animation, five source lights, Arabic-first story
/// captions and a deterministic skip path.
/// </summary>
public partial class OpeningCinematic : Control
{
    private static readonly string[] ArabicCaptions =
    [
        "منذ فجر أثيريا، حفظت خمسة ينابيع قديمة توازن العالم.",
        "قوة الطبيعة واللهب والجليد والحياة والنجوم أبقت الممالك في سلام.",
        "لكن الصدع شقّ السماء، وانطفأ نور الينابيع واحداً تلو الآخر.",
        "سقطت الممالك، واستيقظت مخلوقات لم يعرفها البشر إلا في الأساطير.",
        "وفي قلب الغابة، استيقظ محارب يحمل علامة الصدع... ولا يعرف لماذا اختارته."
    ];

    private static readonly string[] EnglishCaptions =
    [
        "Since the first dawn of Aetheria, five ancient sources guarded the balance of the world.",
        "Nature, fire, ice, life and the stars kept the kingdoms in harmony.",
        "Then the Rift tore the sky open, and the sources began to fall silent.",
        "Kingdoms crumbled. Creatures long forgotten stirred beneath the old lands.",
        "Deep within the forest, a warrior awoke bearing the Rift's mark... with no memory of why."
    ];

    private const double Duration = 23.5;
    private const string RegionAsset = "res://art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx";
    private const string HeroAsset = "res://art/characters/EOTR_Hero_RiftAwakening.fbx";

    private SubViewport? _viewport;
    private Camera3D? _camera;
    private Node3D? _cameraRig;
    private HeroAnimationDriver? _heroAnimationDriver;
    private Node3D? _riftLookTarget;
    private MeshInstance3D? _riftPortal;
    private MeshInstance3D? _riftOuterRim;
    private ShaderMaterial? _riftPortalMaterial;
    private OmniLight3D? _riftPulseLight;
    private bool _riftRevealStarted;
    private float _riftRevealElapsed;
    private Label? _caption;
    private Label? _chapter;
    private Label? _title;
    private ColorRect? _fade;
    private Button? _skip;
    private double _elapsed;
    private int _captionIndex = -1;
    private bool _finished;
    private Tween? _fadeTween;

    public static bool HasOriginalCinematicAssets() =>
        ResourceLoader.Exists(RegionAsset) &&
        ResourceLoader.Exists(HeroAsset);

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        AudioManager.Instance.SetMusicState("opening", 2.8f);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        BuildThreeDimensionalStage();
        BuildPresentationLayer();
        StartCameraChoreography();
        SetCaption(0);

        _fadeTween = CreateTween();
        _fadeTween.TweenProperty(_fade!, "color:a", 0f, 1.8f)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        _fadeTween.Parallel().TweenProperty(_title!, "modulate:a", 1f, 1.35f)
            .SetDelay(.45f);
    }

    private void BuildThreeDimensionalStage()
    {
        var viewportContainer = new SubViewportContainer
        {
            Name = "Cinematic3D",
            Stretch = true,
            StretchShrink = 2,
            MouseFilter = MouseFilterEnum.Ignore
        };
        viewportContainer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(viewportContainer);

        _viewport = new SubViewport
        {
            Name = "CinematicWorld",
            OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            HandleInputLocally = false
        };
        viewportContainer.AddChild(_viewport);

        var worldRoot = new Node3D { Name = "AetheriaOpeningStage" };
        _viewport.AddChild(worldRoot);

        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(.008f, .018f, .045f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(.34f, .48f, .68f),
            AmbientLightEnergy = .78f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            FogEnabled = true,
            FogLightColor = new Color(.075f, .15f, .25f),
            FogDensity = .012f,
            GlowEnabled = true,
            GlowIntensity = .52f,
            GlowStrength = .78f
        };
        worldRoot.AddChild(new WorldEnvironment { Environment = environment });

        _cameraRig = new Node3D { Name = "CinematicCameraRig" };
        worldRoot.AddChild(_cameraRig);
        _camera = new Camera3D
        {
            Name = "OpeningCamera",
            Position = new Vector3(0, 3.15f, 15.5f),
            Fov = 48f,
            Current = true
        };
        _cameraRig.AddChild(_camera);
        _camera.LookAt(new Vector3(0, 1.45f, -3f));

        worldRoot.AddChild(new DirectionalLight3D
        {
            Name = "CinematicKeyLight",
            RotationDegrees = new Vector3(-36f, -28f, 0f),
            LightColor = new Color(.72f, .84f, 1f),
            LightEnergy = 1.18f,
            ShadowEnabled = false
        });

        var rimLight = new OmniLight3D
        {
            Name = "HeroRimLight",
            Position = new Vector3(1.8f, 3.5f, 1.5f),
            LightColor = new Color(.16f, .55f, 1f),
            LightEnergy = 2.1f,
            OmniRange = 8.5f,
            ShadowEnabled = false
        };
        worldRoot.AddChild(rimLight);

        AddOriginalStageAsset(worldRoot, RegionAsset,
            "OriginalVerdantReach", new Vector3(0f, -.5f, -17f),
            new Vector3(.66f, .66f, .66f));

        Node3D? hero = AddOriginalStageAsset(worldRoot, HeroAsset,
            "OriginalHeroOpeningRig", new Vector3(0f, 0f, -.6f),
            new Vector3(1.08f, 1.08f, 1.08f));

        if (hero is not null)
        {
            _riftLookTarget = new Node3D
            {
                Name = "RiftRevealLookTarget",
                Position = new Vector3(-3.8f, 2.8f, -7.2f)
            };
            worldRoot.AddChild(_riftLookTarget);

            _heroAnimationDriver = new HeroAnimationDriver
            {
                Name = "OpeningHeroAnimationDriver"
            };
            worldRoot.AddChild(_heroAnimationDriver);
            _heroAnimationDriver.BindOriginalHero(hero);
            _heroAnimationDriver.PlayLocomotionClip("Idle");
        }

        AddFiveSourceLights(worldRoot);
        AddOpeningParticles(worldRoot);
        AddCinematicRift(worldRoot);
    }

    private static Node3D? AddOriginalStageAsset(
        Node3D parent, string path, string name, Vector3 position, Vector3 scale)
    {
        if (!ResourceLoader.Exists(path))
        {
            GD.PushError("[EOTR][CINEMATIC] Required original scene is missing: " + path);
            return null;
        }

        PackedScene? packed = ResourceLoader.Load<PackedScene>(
            path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep);
        if (packed is null)
        {
            GD.PushError("[EOTR][CINEMATIC] Original scene could not be loaded: " + path);
            return null;
        }

        Node? instance = packed.Instantiate();
        if (instance is not Node3D root)
        {
            instance?.QueueFree();
            GD.PushError("[EOTR][CINEMATIC] Original scene must have a Node3D root: " + path);
            return null;
        }

        root.Name = name;
        root.Position = position;
        root.Scale = scale;
        parent.AddChild(root);
        return root;
    }

    private static void AddFiveSourceLights(Node3D parent)
    {
        Color[] sourceColors =
        [
            new Color(.22f, .86f, .48f),
            new Color(1f, .34f, .12f),
            new Color(.28f, .68f, 1f),
            new Color(.1f, .78f, .68f),
            new Color(.72f, .32f, 1f)
        ];

        for (int i = 0; i < sourceColors.Length; i++)
        {
            float angle = Mathf.Tau * i / sourceColors.Length;
            Vector3 position = new(
                Mathf.Cos(angle) * 5.4f,
                1.6f + Mathf.Sin(angle * 2f) * .45f,
                -5.5f + Mathf.Sin(angle) * 2f);

            var material = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(sourceColors[i].R, sourceColors[i].G, sourceColors[i].B, .9f),
                EmissionEnabled = true,
                Emission = sourceColors[i],
                EmissionEnergyMultiplier = 2.2f
            };
            var sourceOrb = new MeshInstance3D
            {
                Name = "AncientSourceOrb_" + (i + 1),
                Position = position,
                Mesh = new SphereMesh
                {
                    Radius = .24f,
                    Height = .48f,
                    RadialSegments = 16,
                    Rings = 8,
                    Material = material
                }
            };
            parent.AddChild(sourceOrb);

            var source = new OmniLight3D
            {
                Name = "AncientSourceLight_" + (i + 1),
                Position = position,
                LightColor = sourceColors[i],
                LightEnergy = .85f,
                OmniRange = 5.8f,
                ShadowEnabled = false
            };
            parent.AddChild(source);
        }
    }

    private static void AddOpeningParticles(Node3D parent)
    {
        var processMaterial = new ParticleProcessMaterial
        {
            Direction = Vector3.Up,
            Spread = 180f,
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(12f, 3.2f, 12f),
            Gravity = new Vector3(0f, .12f, 0f),
            InitialVelocityMin = .08f,
            InitialVelocityMax = .52f,
            ScaleMin = .018f,
            ScaleMax = .055f,
            Color = new Color(.45f, .73f, 1f, .58f)
        };

        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoColor = new Color(.42f, .72f, 1f, .6f),
            EmissionEnabled = true,
            Emission = new Color(.32f, .68f, 1f),
            EmissionEnergyMultiplier = 1.15f
        };

        var particles = new GpuParticles3D
        {
            Name = "AetherMotes",
            Amount = 42,
            Lifetime = 7f,
            Emitting = true,
            ProcessMaterial = processMaterial
        };
        particles.SetDrawPassMesh(0, new SphereMesh
        {
            Radius = .035f,
            Height = .07f,
            RadialSegments = 6,
            Rings = 3,
            Material = material
        });
        particles.DrawPasses = 1;
        parent.AddChild(particles);
    }

    private void AddCinematicRift(Node3D parent)
    {
        Shader? shader = GD.Load<Shader>("res://shaders/eotr_rift_portal.gdshader");
        if (shader is null)
        {
            GD.PushError("[EOTR][CINEMATIC] The mobile Rift portal shader is missing.");
            return;
        }

        _riftPortalMaterial = new ShaderMaterial
        {
            Shader = shader,
            ResourceName = "EOTR_OpeningCinematic_RiftTear"
        };
        _riftPortalMaterial.SetShaderParameter(
            "portal_color", new Color(.12f, .035f, .66f, 1f));
        _riftPortalMaterial.SetShaderParameter(
            "core_color", new Color(.48f, .74f, 1f, 1f));
        _riftPortalMaterial.SetShaderParameter(
            "rim_color", new Color(.22f, .55f, 1f, 1f));
        _riftPortalMaterial.SetShaderParameter("portal_intensity", .18f);
        _riftPortalMaterial.SetShaderParameter("vortex_speed", .42f);
        _riftPortalMaterial.SetShaderParameter("swirl_scale", 8.6f);
        _riftPortalMaterial.SetShaderParameter("distortion_strength", .095f);

        var portal = new MeshInstance3D
        {
            Name = "CinematicRiftPortal",
            Mesh = new PlaneMesh
            {
                Size = new Vector2(7.8f, 10.2f)
            },
            MaterialOverride = _riftPortalMaterial,
            Position = new Vector3(-3.8f, 2.8f, -7.35f),
            RotationDegrees = new Vector3(90f, 0f, -7f),
            Scale = new Vector3(.82f, 1.0f, 1f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        portal.AddToGroup("opening_cinematic_fx");
        portal.SetMeta("eotr_cinematic_event", "rift_reveal");
        parent.AddChild(portal);
        _riftPortal = portal;

        _riftPulseLight = new OmniLight3D
        {
            Name = "CinematicRiftPulseLight",
            Position = new Vector3(-3.8f, 2.8f, -6.65f),
            LightColor = new Color(.24f, .48f, 1f),
            LightEnergy = 0f,
            OmniRange = 10.5f,
            ShadowEnabled = false
        };
        _riftPulseLight.AddToGroup("opening_cinematic_fx");
        parent.AddChild(_riftPulseLight);

        // A narrow broken ring gives the tear a readable silhouette even when
        // the animated portal membrane is between bright vortex pulses.
        var ringMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(.20f, .42f, 1f, .82f),
            EmissionEnabled = true,
            Emission = new Color(.12f, .34f, 1f),
            EmissionEnergyMultiplier = .85f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha
        };
        var ring = new MeshInstance3D
        {
            Name = "CinematicRiftOuterRim",
            Mesh = new TorusMesh
            {
                InnerRadius = 3.35f,
                OuterRadius = 3.52f,
                Rings = 8,
                RingSegments = 56
            },
            MaterialOverride = ringMaterial,
            Position = new Vector3(-3.8f, 2.8f, -7.42f),
            RotationDegrees = new Vector3(90f, 0f, -7f),
            Scale = new Vector3(.82f, 1.22f, .32f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        ring.AddToGroup("opening_cinematic_fx");
        parent.AddChild(ring);
        _riftOuterRim = ring;
    }

    private void BuildPresentationLayer()
    {
        _chapter = new Label
        {
            Name = "ChapterEyebrow",
            Text = LocaleService.Instance.IsRtl ? "حكاية أثيريا" : "THE CHRONICLES OF AETHERIA",
            AnchorLeft = .1f,
            AnchorRight = .9f,
            AnchorTop = .08f,
            AnchorBottom = .13f,
            HorizontalAlignment = HorizontalAlignment.Center,
            Modulate = new Color(.7f, .88f, 1f, 0f)
        };
        _chapter.AddThemeFontSizeOverride("font_size", 15);
        _chapter.AddThemeColorOverride("font_color", new Color(.56f, .82f, 1f));
        AddChild(_chapter);

        _title = new Label
        {
            Name = "OpeningTitle",
            Text = LocaleService.Instance.IsRtl ? "أصداء الصدع" : "ECHOES OF THE RIFT",
            AnchorLeft = .08f,
            AnchorRight = .92f,
            AnchorTop = .15f,
            AnchorBottom = .25f,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Modulate = new Color(1f, 1f, 1f, 0f)
        };
        _title.AddThemeFontSizeOverride("font_size", 46);
        _title.AddThemeColorOverride("font_color", new Color(.84f, .94f, 1f));
        AddChild(_title);

        var bottomShade = new ColorRect
        {
            Name = "CinematicCaptionShade",
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = .7f,
            AnchorBottom = 1f,
            Color = new Color(.006f, .012f, .035f, .88f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(bottomShade);

        _caption = new Label
        {
            Name = "StoryCaption",
            AnchorLeft = .09f,
            AnchorRight = .91f,
            AnchorTop = .75f,
            AnchorBottom = .9f,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = new Color(1f, 1f, 1f, 0f)
        };
        _caption.AddThemeFontSizeOverride("font_size", 24);
        _caption.AddThemeColorOverride("font_color", new Color(.94f, .97f, 1f));
        AddChild(_caption);

        _skip = new Button
        {
            Name = "SkipCinematic",
            Text = LocaleService.Instance.IsRtl ? "تخطي المقدمة  ›" : "SKIP INTRO  ›",
            AnchorLeft = .76f,
            AnchorRight = .95f,
            AnchorTop = .91f,
            AnchorBottom = .98f,
            Modulate = new Color(1f, 1f, 1f, .86f)
        };
        _skip.Pressed += Finish;
        AddChild(_skip);

        _fade = new ColorRect
        {
            Name = "OpeningFade",
            Color = Colors.Black,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _fade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_fade);

        LocaleService.Instance.ApplyDirection(this);
    }

    private void StartCameraChoreography()
    {
        if (_camera is null || _cameraRig is null)
            return;

        Tween cameraTween = CreateTween();
        cameraTween.SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.InOut);
        cameraTween.TweenProperty(
            _camera, new NodePath("position"),
            new Vector3(0f, 2.45f, 9.6f), 7.2f);
        cameraTween.Parallel().TweenProperty(
            _cameraRig, new NodePath("rotation:y"), -.24f, 7.2f);
        cameraTween.Chain().TweenInterval(3.2f);
        cameraTween.TweenProperty(
            _camera, new NodePath("position"),
            new Vector3(-.75f, 2.05f, 7.4f), 4.8f);
        cameraTween.Parallel().TweenProperty(
            _cameraRig, new NodePath("rotation:y"), .28f, 4.8f);
        cameraTween.TweenCallback(Callable.From(StartRiftRevealBeat));
    }

    private void StartRiftRevealBeat()
    {
        if (_riftRevealStarted || _finished ||
            _heroAnimationDriver is null ||
            !GodotObject.IsInstanceValid(_heroAnimationDriver))
            return;

        _riftRevealStarted = true;
        _riftRevealElapsed = 0f;
        if (_riftPortal is not null && GodotObject.IsInstanceValid(_riftPortal))
            _riftPortal.Visible = true;
        if (_riftPulseLight is not null && GodotObject.IsInstanceValid(_riftPulseLight))
            _riftPulseLight.LightEnergy = .12f;

        if (_riftOuterRim is not null && GodotObject.IsInstanceValid(_riftOuterRim))
            _riftOuterRim.Visible = true;

        _heroAnimationDriver.SetLookTarget(_riftLookTarget);
        if (!_heroAnimationDriver.PlayAction("Cinematic_RiftAwakening"))
        {
            _riftRevealStarted = false;
            if (_riftPortal is not null && GodotObject.IsInstanceValid(_riftPortal))
                _riftPortal.Visible = false;
            if (_riftOuterRim is not null && GodotObject.IsInstanceValid(_riftOuterRim))
                _riftOuterRim.Visible = false;
            if (_riftPulseLight is not null && GodotObject.IsInstanceValid(_riftPulseLight))
                _riftPulseLight.LightEnergy = 0f;
            GD.PushWarning("[EOTR][CINEMATIC] Original hero rig has no Rift Awakening performance clip.");
            return;
        }

        double awakeningDuration = Math.Clamp(
            _heroAnimationDriver.GetClipLength("Cinematic_RiftAwakening", 1.6f),
            1.0f, 3.0f);
        Tween revealBeat = CreateTween();
        revealBeat.TweenInterval(awakeningDuration + .18);
        revealBeat.TweenCallback(Callable.From(() =>
        {
            if (_finished || _heroAnimationDriver is null ||
                !GodotObject.IsInstanceValid(_heroAnimationDriver))
                return;

            _heroAnimationDriver.PlayFacialExpression("Facial_Surprise");
            double expressionDuration = Math.Clamp(
                _heroAnimationDriver.GetClipLength("Facial_Surprise", .55f), .25, 1.2);
            Tween expressionBeat = CreateTween();
            expressionBeat.TweenInterval(expressionDuration + .12);
            expressionBeat.TweenCallback(Callable.From(() =>
            {
                if (_finished || _heroAnimationDriver is null ||
                    !GodotObject.IsInstanceValid(_heroAnimationDriver))
                    return;

                _heroAnimationDriver.SetLookTarget(null);
                _heroAnimationDriver.PlayLocomotionClip("Idle");
            }));
        }));
    }

    public override void _Process(double delta)
    {
        if (_finished)
            return;

        _elapsed += delta;
        UpdateRiftRevealPresentation((float)delta);

        int index = Math.Min(ArabicCaptions.Length - 1,
            (int)(_elapsed / (Duration / ArabicCaptions.Length)));
        if (index != _captionIndex)
            SetCaption(index);

        if (_elapsed >= Duration)
            Finish();
    }

    private void UpdateRiftRevealPresentation(float delta)
    {
        if (!_riftRevealStarted || _riftRevealPortalIsUnavailable())
            return;

        _riftRevealElapsed += delta;
        float opening = Mathf.Clamp(_riftRevealElapsed / 1.15f, 0f, 1f);
        opening = opening * opening * (3f - 2f * opening);
        float pulse = .88f + .12f * MathF.Sin(_riftRevealElapsed * 5.2f);
        float closing = Mathf.Clamp((_riftRevealElapsed - 4.85f) / 1.05f, 0f, 1f);
        float intensity = Mathf.Lerp(.22f, 3.15f, opening) * pulse;
        intensity *= 1f - closing;

        _riftPortalMaterial!.SetShaderParameter("portal_intensity", intensity);
        if (_riftPulseLight is not null && GodotObject.IsInstanceValid(_riftPulseLight))
        {
            _riftPulseLight.LightEnergy = Mathf.Lerp(.12f, 2.55f, opening) *
                (.84f + .16f * MathF.Sin(_riftRevealElapsed * 4.6f)) *
                (1f - closing);
        }

        if (_riftRevealElapsed >= 5.95f)
        {
            if (_riftPortal is not null && GodotObject.IsInstanceValid(_riftPortal))
                _riftPortal.Visible = false;
            if (_riftPulseLight is not null && GodotObject.IsInstanceValid(_riftPulseLight))
                _riftPulseLight.LightEnergy = 0f;
            if (_riftOuterRim is not null && GodotObject.IsInstanceValid(_riftOuterRim))
                _riftOuterRim.Visible = false;
        }
    }

    private bool _riftRevealPortalIsUnavailable() =>
        _riftPortal is null || !GodotObject.IsInstanceValid(_riftPortal) ||
        _riftPortalMaterial is null || !GodotObject.IsInstanceValid(_riftPortalMaterial);

    private void SetCaption(int index)
    {
        _captionIndex = Math.Clamp(index, 0, ArabicCaptions.Length - 1);
        if (_caption is null)
            return;

        string[] captions = LocaleService.Instance.IsRtl ? ArabicCaptions : EnglishCaptions;
        Tween tween = CreateTween();
        tween.TweenProperty(_caption, new NodePath("modulate:a"), 0f, .18f);
        tween.TweenCallback(Callable.From(() =>
        {
            if (_finished || _caption is null || !GodotObject.IsInstanceValid(_caption))
                return;
            _caption.Text = captions[_captionIndex];
        }));
        tween.TweenProperty(_caption, new NodePath("modulate:a"), 1f, .34f)
            .SetDelay(.05f);
    }

    private void Finish()
    {
        if (_finished)
            return;

        _finished = true;
        AudioManager.Instance.PlayOneShot("ui_back", .65f);
        _fadeTween?.Kill();

        Tween fadeOut = CreateTween();
        fadeOut.TweenProperty(_fade!, "color:a", 1f, .42f);
        fadeOut.TweenCallback(Callable.From(() =>
            GetTree().ChangeSceneToFile("res://scenes/gameplay.tscn")));
    }
}
