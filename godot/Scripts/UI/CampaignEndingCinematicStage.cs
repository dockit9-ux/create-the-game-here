using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.UI;

/// <summary>
/// Dedicated 3D epilogue stage for the three permanent campaign routes.
/// It reuses the original Blender hero-form and Rift Sovereign FBX rigs,
/// then adds route-specific mobile lighting, an ancient-source ring and a
/// bounded particle layer. This is a presentation layer over the existing
/// campaign outcome; it does not alter story choices, rewards or save flags.
/// </summary>
public partial class CampaignEndingCinematicStage : Control
{
    private const string BossAsset =
        "res://art/bosses/EOTR_Boss_boss_rift_sovereign.fbx";
    private const string CitadelBackdropAsset =
        "res://art/regions_aaa/hollow_citadel/EOTR_HollowCitadel_AAA_Environment_LOD2.fbx";

    private SubViewport? _viewport;
    private Node3D? _worldRoot;
    private Node3D? _cameraRig;
    private Camera3D? _camera;
    private Node3D? _hero;
    private Node3D? _boss;
    private Node3D? _backdrop;
    private MeshInstance3D? _riftRing;
    private MeshInstance3D? _groundSigil;
    private OmniLight3D? _routeLight;
    private GpuParticles3D? _motes;
    private PanelContainer? _epiloguePanel;
    private Label? _epilogueTitle;
    private Label? _epilogueBody;
    private Label? _decisionRecap;
    private Button? _closeButton;
    private double _elapsed;
    private bool _epilogueRevealed;

    public event Action? CloseRequested;
    private Color _accent = new(.38f, .68f, .95f);

    public CampaignEndingRoute Route { get; private set; } = CampaignEndingRoute.Unresolved;
    public string HeroFormId { get; private set; } = "rift_awakening";
    public string HeroAssetPath { get; private set; } = "";
    public string BossAssetPath => BossAsset;
    public string HeroPerformanceClip { get; private set; } = "";
    public string BossPerformanceClip { get; private set; } = "";
    public bool IsStageReady { get; private set; }
    public bool HasOriginalHeroRig => _hero is not null && GodotObject.IsInstanceValid(_hero);
    public bool HasOriginalBossRig => _boss is not null && GodotObject.IsInstanceValid(_boss);
    public bool HasOriginalCitadelBackdrop =>
        _backdrop is not null && GodotObject.IsInstanceValid(_backdrop);
    public SubViewport? RenderViewport => _viewport;
    public Camera3D? StageCamera => _camera;
    public int ParticleBudget => _motes?.Amount ?? 0;
    public Color RouteAccent => _accent;

    public static string GetHeroAssetPath(string formId)
    {
        string normalized = GameCatalog.NormalizeFormId(formId);
        string suffix = normalized switch
        {
            "wildheart_ascension" => "WildheartAscension",
            "astral_ascendant" => "AstralAscendant",
            "rift_sovereign" => "RiftSovereign",
            _ => "RiftAwakening"
        };
        return $"res://art/characters/EOTR_Hero_{suffix}.fbx";
    }

    public static Color GetRouteAccent(CampaignEndingRoute route) => route switch
    {
        CampaignEndingRoute.Restoration => new Color(.28f, .92f, .57f),
        CampaignEndingRoute.Containment => new Color(.72f, .34f, 1f),
        _ => new Color(.34f, .68f, 1f)
    };

    public static string GetHeroEndingPerformanceClip(CampaignEndingRoute route) => route switch
    {
        CampaignEndingRoute.Restoration => "Victory",
        CampaignEndingRoute.Containment => "Cast",
        _ => "Victory"
    };

    public static bool HasOriginalAssets(string formId) =>
        ResourceLoader.Exists(GetHeroAssetPath(formId)) &&
        ResourceLoader.Exists(BossAsset) &&
        ResourceLoader.Exists(CitadelBackdropAsset);

    public void Configure(CampaignEndingRoute route, string heroFormId)
    {
        if (IsInsideTree())
            throw new InvalidOperationException(
                "Campaign ending cinematic must be configured before entering the scene tree.");

        Route = route is CampaignEndingRoute.Restoration or
            CampaignEndingRoute.Balance or CampaignEndingRoute.Containment
            ? route
            : CampaignEndingRoute.Balance;
        HeroFormId = GameCatalog.NormalizeFormId(heroFormId);
        if (!GameCatalog.Forms.ContainsKey(HeroFormId))
            HeroFormId = "rift_awakening";
        HeroAssetPath = GetHeroAssetPath(HeroFormId);
        _accent = GetRouteAccent(Route);
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildViewportStage();
        IsStageReady = HasOriginalHeroRig && HasOriginalBossRig &&
            HasOriginalCitadelBackdrop &&
            _viewport is not null && _camera is not null &&
            _riftRing is not null && _groundSigil is not null &&
            _motes is { Amount: 36 };
        if (!IsStageReady)
        {
            GD.PushError(
                $"[EOTR][ENDING_STAGE] Original 3D epilogue stage failed: " +
                $"hero={HeroAssetPath}; heroLoaded={HasOriginalHeroRig}; bossLoaded={HasOriginalBossRig}; " +
                $"route={Route}.");
        }
        else if (AudioManager.Instance is { } audio &&
            GodotObject.IsInstanceValid(audio))
        {
            audio.BeginCampaignEnding(Route);
        }
        BuildEpilogueOverlay();
    }

    private void BuildEpilogueOverlay()
    {
        bool english = LocaleService.Instance.CurrentLocale == "en";
        string title = CampaignConsequenceCatalog.GetEndingTitle(Route, english);
        string body = CampaignConsequenceCatalog.GetEndingBody(Route, english);
        IReadOnlyList<string> recap = CampaignConsequenceCatalog.GetDecisionRecapLines(
            QuestService.Instance.StoryChoices, english);

        _epiloguePanel = new PanelContainer
        {
            Name = "CampaignEpilogueSummary",
            Visible = false,
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = MouseFilterEnum.Stop,
            ProcessMode = ProcessModeEnum.Always
        };
        _epiloguePanel.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _epiloguePanel.OffsetLeft = 28f;
        _epiloguePanel.OffsetRight = -28f;
        _epiloguePanel.OffsetTop = -232f;
        _epiloguePanel.OffsetBottom = -22f;
        Theme? theme = ResourceLoader.Load<Theme>("res://ui/themes/eotr_mobile_theme.tres");
        if (theme is not null)
            _epiloguePanel.Theme = theme;
        AddChild(_epiloguePanel);

        var content = new VBoxContainer
        {
            Name = "EpilogueSummaryContent",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Theme = theme
        };
        _epiloguePanel.AddChild(content);

        _epilogueTitle = new Label
        {
            Name = "EpilogueTitle",
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(0f, 34f),
            Theme = theme
        };
        content.AddChild(_epilogueTitle);

        _epilogueBody = new Label
        {
            Name = "EpilogueBody",
            Text = body,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(0f, 58f),
            Theme = theme
        };
        content.AddChild(_epilogueBody);

        _decisionRecap = new Label
        {
            Name = "EpilogueDecisionRecap",
            Text = recap.Count == 0
                ? (english ? "No regional decision recap is available." : "لا يتوفر ملخص لقرارات المناطق.")
                : string.Join("\n", recap.Select(line => "• " + line)),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(0f, 60f),
            Theme = theme
        };
        content.AddChild(_decisionRecap);

        _closeButton = new Button
        {
            Name = "EpilogueReturnButton",
            Text = english ? "Return to the world" : "العودة إلى العالم",
            CustomMinimumSize = new Vector2(0f, 48f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Theme = theme
        };
        _closeButton.Pressed += () => CloseRequested?.Invoke();
        content.AddChild(_closeButton);
    }

    private void BuildViewportStage()
    {
        var container = new SubViewportContainer
        {
            Name = "EndingStageViewportContainer",
            Stretch = true,
            StretchShrink = 2,
            MouseFilter = MouseFilterEnum.Ignore
        };
        container.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(container);

        _viewport = new SubViewport
        {
            Name = "EndingStageWorld",
            OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            HandleInputLocally = false
        };
        container.AddChild(_viewport);

        _worldRoot = new Node3D { Name = "CampaignEpilogueWorld" };
        _viewport.AddChild(_worldRoot);
        BuildLightingAndEnvironment();
        BuildCamera();
        BuildOriginalCharacters();
        BuildEpilogueArchitecture();
        BuildRouteEnergy();
    }

    private void BuildLightingAndEnvironment()
    {
        if (_worldRoot is null)
            return;

        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(.004f, .008f, .025f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(.34f, .42f, .62f),
            AmbientLightEnergy = .82f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            FogEnabled = true,
            FogLightColor = _accent.Darkened(.62f),
            FogDensity = .014f,
            GlowEnabled = true,
            GlowIntensity = .44f,
            GlowStrength = .72f
        };
        _worldRoot.AddChild(new WorldEnvironment
        {
            Name = "EpilogueWorldEnvironment",
            Environment = environment
        });

        _worldRoot.AddChild(new DirectionalLight3D
        {
            Name = "EpilogueKeyLight",
            RotationDegrees = new Vector3(-34f, -26f, 0f),
            LightColor = new Color(.74f, .84f, 1f),
            LightEnergy = 1.12f,
            ShadowEnabled = false
        });

        _worldRoot.AddChild(new OmniLight3D
        {
            Name = "HeroEpilogueRimLight",
            Position = new Vector3(-3.2f, 3.8f, 2.1f),
            LightColor = _accent.Lightened(.18f),
            LightEnergy = 2.25f,
            OmniRange = 10f,
            ShadowEnabled = false
        });
    }

    private void BuildCamera()
    {
        if (_worldRoot is null)
            return;

        _cameraRig = new Node3D { Name = "CampaignEpilogueCameraRig" };
        _worldRoot.AddChild(_cameraRig);
        _camera = new Camera3D
        {
            Name = "CampaignEpilogueCamera",
            Position = new Vector3(0f, 3.45f, 13.4f),
            Fov = 45f,
            Current = true
        };
        _cameraRig.AddChild(_camera);
        _camera.LookAt(new Vector3(0f, 1.6f, -1.25f));
    }

    private void BuildOriginalCharacters()
    {
        if (_worldRoot is null)
            return;

        _hero = AddOriginalModel(
            _worldRoot, HeroAssetPath, "EndingHero_" + HeroFormId,
            new Vector3(-2.05f, 0f, .25f),
            new Vector3(.94f, .94f, .94f),
            idleClip: "Idle");
        AnimationPlayer? heroAnimation =
            _hero is null ? null : FindDescendants<AnimationPlayer>(_hero).FirstOrDefault();
        HeroPerformanceClip = PlayBestClip(
            heroAnimation, GetHeroEndingPerformanceClip(Route));

        _boss = AddOriginalModel(
            _worldRoot, BossAsset, "EndingRiftSovereign",
            new Vector3(2.05f, 0f, -.8f),
            new Vector3(.86f, .86f, .86f),
            idleClip: "Idle");
        AnimationPlayer? bossAnimation =
            _boss is null ? null : FindDescendants<AnimationPlayer>(_boss).FirstOrDefault();
        BossPerformanceClip = PlayBestClip(bossAnimation, "Defeat");
    }

    private static Node3D? AddOriginalModel(
        Node3D parent,
        string resourcePath,
        string nodeName,
        Vector3 position,
        Vector3 scale,
        string idleClip)
    {
        if (!ResourceLoader.Exists(resourcePath, "PackedScene"))
        {
            GD.PushError("[EOTR][ENDING_STAGE] Original FBX scene is missing: " + resourcePath);
            return null;
        }

        PackedScene? packed = ResourceLoader.Load<PackedScene>(
            resourcePath, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep);
        Node? instance = null;
        try
        {
            instance = packed?.Instantiate();
        }
        finally
        {
            packed?.Dispose();
        }
        if (instance is not Node3D root)
        {
            instance?.QueueFree();
            GD.PushError("[EOTR][ENDING_STAGE] Original FBX root is not Node3D: " + resourcePath);
            return null;
        }

        root.Name = nodeName;
        root.Position = position;
        root.Scale = scale;
        parent.AddChild(root);

        AnimationPlayer? animationPlayer =
            FindDescendants<AnimationPlayer>(root).FirstOrDefault();
        PlayBestClip(animationPlayer, idleClip);
        return root;
    }

    private static string PlayBestClip(AnimationPlayer? animationPlayer, string preferredClip)
    {
        if (animationPlayer is null ||
            !GodotObject.IsInstanceValid(animationPlayer))
            return "";

        foreach (StringName animationName in animationPlayer.GetAnimationList())
        {
            string canonical = CanonicalClipName(animationName.ToString());
            if (string.Equals(canonical, preferredClip, StringComparison.OrdinalIgnoreCase))
            {
                animationPlayer.Play(animationName);
                return canonical;
            }
        }

        string[] clips = animationPlayer.GetAnimationList();
        if (clips.Length > 0)
        {
            animationPlayer.Play(clips[0]);
            return CanonicalClipName(clips[0]);
        }
        return "";
    }

    private void BuildEpilogueArchitecture()
    {
        if (_worldRoot is null)
            return;

        // Use the authored Hollow Citadel HLOD2 mesh as a low-cost real backdrop.
        // Hero and boss remain the original Blender rigs in the near field.
        _backdrop = AddOriginalModel(
            _worldRoot, CitadelBackdropAsset, "OriginalHollowCitadelEpilogueBackdrop",
            new Vector3(0f, -1.1f, -17f),
            new Vector3(.48f, .48f, .48f),
            idleClip: "Idle");
        if (_backdrop is not null)
        {
            foreach (AnimationPlayer animationPlayer in
                FindDescendants<AnimationPlayer>(_backdrop).ToArray())
                animationPlayer.Stop();
        }

        var floorMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(.025f, .035f, .068f),
            Metallic = .28f,
            Roughness = .62f
        };
        _worldRoot.AddChild(new MeshInstance3D
        {
            Name = "EpilogueObsidianStageFloor",
            Mesh = new PlaneMesh { Size = new Vector2(20f, 18f) },
            MaterialOverride = floorMaterial,
            Position = new Vector3(0f, -.025f, -1.5f)
        });

        var platformMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(.065f, .085f, .13f),
            Metallic = .56f,
            Roughness = .42f
        };
        _worldRoot.AddChild(new MeshInstance3D
        {
            Name = "EpilogueSharedDais",
            Mesh = new CylinderMesh
            {
                TopRadius = 4.4f,
                BottomRadius = 4.6f,
                Height = .22f,
                RadialSegments = 64,
                Rings = 2
            },
            MaterialOverride = platformMaterial,
            Position = new Vector3(0f, .035f, -1.5f)
        });
    }

    private void BuildRouteEnergy()
    {
        if (_worldRoot is null)
            return;

        var energyMaterial = CreateEnergyMaterial(_accent, 2.15f, .88f);
        _riftRing = new MeshInstance3D
        {
            Name = "CampaignRiftConvergenceRing",
            Mesh = new TorusMesh
            {
                InnerRadius = 2.65f,
                OuterRadius = 2.8f,
                Rings = 12,
                RingSegments = 56
            },
            MaterialOverride = energyMaterial,
            Position = new Vector3(0f, 3.05f, -5.4f),
            Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f),
            Scale = new Vector3(1f, 1.18f, 1f)
        };
        _worldRoot.AddChild(_riftRing);

        _groundSigil = new MeshInstance3D
        {
            Name = "CampaignRouteGroundSigil",
            Mesh = new TorusMesh
            {
                InnerRadius = 3.4f,
                OuterRadius = 3.52f,
                Rings = 10,
                RingSegments = 64
            },
            MaterialOverride = CreateEnergyMaterial(_accent.Lightened(.22f), 1.25f, .58f),
            Position = new Vector3(0f, .16f, -1.5f),
            Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f)
        };
        _worldRoot.AddChild(_groundSigil);

        _routeLight = new OmniLight3D
        {
            Name = "CampaignRouteCoreLight",
            Position = new Vector3(0f, 2f, -5.1f),
            LightColor = _accent,
            LightEnergy = 1.25f,
            OmniRange = 12f,
            ShadowEnabled = false
        };
        _worldRoot.AddChild(_routeLight);

        _worldRoot.AddChild(new MeshInstance3D
        {
            Name = "CampaignRiftPillar",
            Mesh = new CylinderMesh
            {
                TopRadius = .045f,
                BottomRadius = .18f,
                Height = 3.1f,
                RadialSegments = 12,
                Rings = 2
            },
            MaterialOverride = CreateEnergyMaterial(_accent.Lightened(.1f), 2.7f, .56f),
            Position = new Vector3(0f, 1.6f, -5.45f)
        });

        var moteMaterial = CreateEnergyMaterial(_accent.Lightened(.25f), 1.25f, .48f);
        var process = new ParticleProcessMaterial
        {
            Direction = Vector3.Up,
            Spread = 180f,
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(8f, 3.4f, 7f),
            Gravity = new Vector3(.02f, .16f, -.02f),
            InitialVelocityMin = .035f,
            InitialVelocityMax = .26f,
            ScaleMin = .014f,
            ScaleMax = .05f,
            Color = new Color(_accent.R, _accent.G, _accent.B, .65f)
        };
        _motes = new GpuParticles3D
        {
            Name = "CampaignEpilogueMotes",
            Amount = 36,
            Lifetime = 7f,
            Emitting = true,
            LocalCoords = true,
            ProcessMaterial = process,
            VisibilityAabb = new Aabb(new Vector3(-10f, -4f, -10f), new Vector3(20f, 9f, 20f)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            DrawPass1 = new SphereMesh
            {
                Radius = .035f,
                Height = .07f,
                RadialSegments = 6,
                Rings = 3,
                Material = moteMaterial
            }
        };
        _worldRoot.AddChild(_motes);
        BuildRouteLandmarks();
    }

    private void BuildRouteLandmarks()
    {
        if (_worldRoot is null)
            return;

        StandardMaterial3D stone = new()
        {
            AlbedoColor = new Color(.075f, .09f, .14f),
            Metallic = .48f,
            Roughness = .46f
        };
        StandardMaterial3D metal = CreateEnergyMaterial(
            _accent.Lightened(.16f), Route == CampaignEndingRoute.Containment ? 1.4f : .92f, .72f);
        StandardMaterial3D inlay = CreateEnergyMaterial(_accent, 2.0f, .8f);
        Vector3[] positions =
        [
            new(-4.25f, .18f, -3.25f),
            new(-3.35f, .18f, -7.05f),
            new(3.35f, .18f, -7.05f),
            new(4.25f, .18f, -3.25f)
        ];

        for (int index = 0; index < positions.Length; index++)
        {
            Vector3 position = positions[index];
            var plinth = new MeshInstance3D
            {
                Name = $"EpilogueRoutePillar_{index}",
                Mesh = new CylinderMesh
                {
                    TopRadius = .28f,
                    BottomRadius = .48f,
                    Height = 1.55f,
                    RadialSegments = 8,
                    Rings = 2
                },
                MaterialOverride = stone,
                Position = position + Vector3.Up * .72f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _worldRoot.AddChild(plinth);

            if (Route == CampaignEndingRoute.Restoration)
            {
                var leaf = new MeshInstance3D
                {
                    Name = $"EpilogueRestorationLeaf_{index}",
                    Mesh = new SphereMesh
                    {
                        Radius = .48f,
                        Height = .96f,
                        RadialSegments = 8,
                        Rings = 5
                    },
                    MaterialOverride = inlay,
                    Position = position + new Vector3(0f, 1.72f, 0f),
                    Scale = new Vector3(.30f, .78f, .14f),
                    Rotation = new Vector3(.12f, 0f, index * .38f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                _worldRoot.AddChild(leaf);
            }
            else if (Route == CampaignEndingRoute.Containment)
            {
                var seal = new MeshInstance3D
                {
                    Name = $"EpilogueContainmentSeal_{index}",
                    Mesh = new TorusMesh
                    {
                        InnerRadius = .34f,
                        OuterRadius = .40f,
                        Rings = 6,
                        RingSegments = 22
                    },
                    MaterialOverride = inlay,
                    Position = position + Vector3.Up * 1.82f,
                    Rotation = new Vector3(Mathf.Pi * .5f, index * .45f, 0f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                _worldRoot.AddChild(seal);
            }
            else
            {
                var balanceOrb = new MeshInstance3D
                {
                    Name = $"EpilogueBalanceOrb_{index}",
                    Mesh = new SphereMesh
                    {
                        Radius = .34f,
                        Height = .68f,
                        RadialSegments = 10,
                        Rings = 6
                    },
                    MaterialOverride = inlay,
                    Position = position + Vector3.Up * 1.78f,
                    Scale = new Vector3(.72f, 1f, .72f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                _worldRoot.AddChild(balanceOrb);
            }

            var capRing = new MeshInstance3D
            {
                Name = $"EpilogueRoutePillarRing_{index}",
                Mesh = new TorusMesh
                {
                    InnerRadius = .29f,
                    OuterRadius = .34f,
                    Rings = 6,
                    RingSegments = 20
                },
                MaterialOverride = metal,
                Position = position + Vector3.Up * 1.42f,
                Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _worldRoot.AddChild(capRing);
        }
    }

    private static StandardMaterial3D CreateEnergyMaterial(
        Color color,
        float energy,
        float alpha)
    {
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = new Color(color.R, color.G, color.B, alpha),
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = energy,
            Roughness = .3f
        };
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        if (_cameraRig is null || !GodotObject.IsInstanceValid(_cameraRig))
            return;

        float t = (float)_elapsed;
        if (!_epilogueRevealed && t >= 10.5f && _epiloguePanel is not null &&
            GodotObject.IsInstanceValid(_epiloguePanel))
        {
            _epilogueRevealed = true;
            _epiloguePanel.Visible = true;
        }
        if (_epilogueRevealed && _epiloguePanel is not null &&
            GodotObject.IsInstanceValid(_epiloguePanel))
        {
            float alpha = Mathf.Clamp((t - 10.5f) / 1.25f, 0f, 1f);
            _epiloguePanel.Modulate = new Color(1f, 1f, 1f, alpha);
        }

        float reveal = Mathf.Clamp(t / 8.5f, 0f, 1f);
        float easedReveal = reveal * reveal * (3f - 2f * reveal);
        if (_camera is not null && GodotObject.IsInstanceValid(_camera))
        {
            _camera.Position = new Vector3(
                0f,
                Mathf.Lerp(3.45f, 3.12f, easedReveal),
                Mathf.Lerp(13.4f, 11.65f, easedReveal));
            _camera.LookAt(new Vector3(0f, 1.6f, Mathf.Lerp(-1.25f, -1.65f, easedReveal)));
        }
        _cameraRig.Rotation = new Vector3(
            0f,
            Mathf.Sin(t * .14f) * .045f,
            Mathf.Sin(t * .21f) * .008f);

        if (_riftRing is not null && GodotObject.IsInstanceValid(_riftRing))
            _riftRing.Rotation = new Vector3(Mathf.Pi * .5f, t * .12f, 0f);
        if (_groundSigil is not null && GodotObject.IsInstanceValid(_groundSigil))
            _groundSigil.Rotation = new Vector3(Mathf.Pi * .5f, -t * .045f, 0f);
        if (_routeLight is not null && GodotObject.IsInstanceValid(_routeLight))
            _routeLight.LightEnergy = 1.08f + (Mathf.Sin(t * 1.4f) + 1f) * .17f;
    }

    public override void _ExitTree()
    {
        if (AudioManager.Instance is { } audio &&
            GodotObject.IsInstanceValid(audio))
            audio.EndCampaignEnding();

        if (_motes is not null && GodotObject.IsInstanceValid(_motes))
            _motes.Emitting = false;

        // AnimationPlayer track caches point at imported Skeleton3D bones.
        // Clear those bindings before the viewport tears down its FBX hierarchies.
        if (_worldRoot is not null && GodotObject.IsInstanceValid(_worldRoot))
        {
            foreach (AnimationPlayer player in
                FindDescendants<AnimationPlayer>(_worldRoot).ToArray())
            {
                if (!GodotObject.IsInstanceValid(player))
                    continue;
                player.Stop();
                player.ClearQueue();
                player.ClearCaches();
            }
        }

        _viewport = null;
        _camera = null;
        _cameraRig = null;
        _worldRoot = null;
        _hero = null;
        _boss = null;
        _backdrop = null;
        _riftRing = null;
        _groundSigil = null;
        _routeLight = null;
        _motes = null;
        _epiloguePanel = null;
        _epilogueTitle = null;
        _epilogueBody = null;
        _decisionRecap = null;
        _closeButton = null;
        IsStageReady = false;
    }

    private static string CanonicalClipName(string source)
    {
        int pipe = source.LastIndexOf('|');
        if (pipe >= 0 && pipe + 1 < source.Length)
            source = source[(pipe + 1)..];
        int slash = source.LastIndexOf('/');
        if (slash >= 0 && slash + 1 < source.Length)
            source = source[(slash + 1)..];
        int colon = source.LastIndexOf(':');
        if (colon >= 0 && colon + 1 < source.Length)
            source = source[(colon + 1)..];
        return source.Trim();
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;
        foreach (Node child in root.GetChildren())
            foreach (T descendant in FindDescendants<T>(child))
                yield return descendant;
    }
}
