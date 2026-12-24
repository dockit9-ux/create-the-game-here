using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Owns the transformation presentation: cinematic camera choreography, form-specific
/// energy language, GPU particles, a ground shockwave and deterministic skip/restore.
/// The hero meshes and animation clips continue to come from the preserved Blender FBX.
/// </summary>
public partial class TransformationCinematicDirector : Node
{
    public readonly record struct FormCinematicProfile(
        string FormId,
        Color Aura,
        Color Secondary,
        float CameraOrbitRadians,
        float CameraFov,
        float RingScale,
        float LightEnergy,
        int ParticleCount,
        float RevealDelay,
        string EntryClip,
        string RevealClip,
        string ExitClip);

    private Node3D? _cameraPivot;
    private Camera3D? _camera;
    private Vector3 _originalCameraRotation;
    private float _originalCameraFov;
    private Node3D? _effectRoot;
    private Tween? _timeline;
    private Tween? _subtitleTimeline;
    private CanvasLayer? _subtitleLayer;
    private PanelContainer? _subtitlePanel;
    private Label? _subtitleSpeaker;
    private Label? _subtitleText;
    private TransformationSubtitleLine? _activeSubtitleLine;
    private Action? _onReveal;
    private Action? _onExit;
    private Action? _onFinished;
    private Action<string>? _playFacialExpression;
    private float _exitDuration = .78f;
    private bool _running;
    private bool _revealed;

    public bool IsRunning => _running;
    public string ActiveFormId { get; private set; } = "";

    public static FormCinematicProfile GetProfile(string formId)
    {
        HeroPresentationProfile identity = HeroPresentationProfiles.Get(formId);
        string canonicalForm = identity.FormId;
        return canonicalForm switch
        {
            "wildheart_ascension" => new(
                canonicalForm,
                identity.PrimaryAccent,
                identity.SecondaryAccent,
                -1.48f, 56f, 9.4f, 3.4f, 64, .82f,
                "Cinematic_Transform_WildheartAscension", "Finisher_Wildheart", "Transform_End"),
            "astral_ascendant" => new(
                canonicalForm,
                identity.PrimaryAccent,
                identity.SecondaryAccent,
                1.92f, 51f, 10.2f, 3.8f, 72, .94f,
                "Cinematic_Transform_AstralAscendant", "Technique_CelestialSpear", "Transform_End"),
            "rift_sovereign" => new(
                canonicalForm,
                identity.PrimaryAccent,
                identity.SecondaryAccent,
                2.55f, 47f, 12.5f, 4.8f, 88, 1.08f,
                "Cinematic_Transform_RiftSovereign", "Ultimate_VoidImpact", "Transform_End"),
            _ => new(
                canonicalForm,
                identity.PrimaryAccent,
                identity.SecondaryAccent,
                1.18f, 59f, 8.1f, 2.8f, 52, .72f,
                "Cinematic_Transform_RiftAwakening", "Technique_RiftBlast", "Transform_End")
        };
    }

    public static bool HasFourDistinctProfiles()
    {
        FormCinematicProfile[] profiles =
        [
            GetProfile("rift_awakening"),
            GetProfile("wildheart_ascension"),
            GetProfile("astral_ascendant"),
            GetProfile("rift_sovereign")
        ];

        return profiles.Select(profile => profile.FormId).Distinct(StringComparer.Ordinal).Count() == 4 &&
            profiles.Select(profile => profile.Aura).Distinct().Count() == 4 &&
            profiles.Select(profile => profile.CameraOrbitRadians).Distinct().Count() == 4 &&
            profiles.Select(profile => profile.ParticleCount).Distinct().Count() == 4 &&
            profiles.Select(profile => profile.EntryClip).Distinct(StringComparer.Ordinal).Count() == 4 &&
            profiles[0].EntryClip == "Cinematic_Transform_RiftAwakening" &&
            profiles[1].EntryClip == "Cinematic_Transform_WildheartAscension" &&
            profiles[2].EntryClip == "Cinematic_Transform_AstralAscendant" &&
            profiles[3].EntryClip == "Cinematic_Transform_RiftSovereign" &&
            profiles.All(profile => profile.ParticleCount is >= 48 and <= 96 &&
                profile.CameraFov is >= 44f and <= 62f &&
                profile.RingScale > 7f && profile.LightEnergy > 2f);
    }

    public void Play(
        Node3D cameraPivot,
        Camera3D camera,
        string formId,
        Action revealForm,
        Action finish,
        Action? beginExit = null,
        float exitDurationSeconds = .78f,
        Action<string>? playFacialExpression = null)
    {
        ArgumentNullException.ThrowIfNull(cameraPivot);
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(revealForm);
        ArgumentNullException.ThrowIfNull(finish);

        if (_running)
            CancelAndRestore();

        FormCinematicProfile profile = GetProfile(formId);
        _cameraPivot = cameraPivot;
        _camera = camera;
        _originalCameraRotation = cameraPivot.Rotation;
        _originalCameraFov = camera.Fov;
        _onReveal = revealForm;
        _onExit = beginExit;
        _onFinished = finish;
        _playFacialExpression = playFacialExpression;
        _exitDuration = Mathf.Clamp(exitDurationSeconds, .35f, 1.8f);
        _running = true;
        _revealed = false;
        ActiveFormId = profile.FormId;

        BuildEnergyPresentation(profile);
        BuildSubtitlePresentation(profile);
        RunCameraAndEnergyChoreography(profile);
    }

    /// <summary>
    /// Cancels visual choreography and restores every camera/effect state.
    /// The owner applies the destination form before calling this on skip.
    /// </summary>
    public void Skip()
    {
        if (!_running)
            return;

        Action? finish = _onFinished;
        CancelAndRestore();
        finish?.Invoke();
    }

    private void BuildEnergyPresentation(FormCinematicProfile profile)
    {
        _effectRoot = new Node3D { Name = "TransformationPresentation_" + profile.FormId };
        AddChild(_effectRoot);

        var coreMaterial = CreateEnergyMaterial(profile.Aura, 1.7f);
        var core = new MeshInstance3D
        {
            Name = "RiftCore",
            Mesh = new SphereMesh
            {
                Radius = .24f,
                Height = .48f,
                RadialSegments = 20,
                Rings = 10
            },
            MaterialOverride = coreMaterial,
            Position = new Vector3(0, 1.13f, 0),
            Scale = Vector3.One * .12f
        };
        _effectRoot.AddChild(core);

        var primaryRingMaterial = CreateEnergyMaterial(profile.Aura, 2.3f);
        var primaryRing = CreateRing("PrimaryShockwave", .78f, .91f, primaryRingMaterial);
        primaryRing.Position = new Vector3(0, .08f, 0);
        primaryRing.Scale = Vector3.One * .12f;
        _effectRoot.AddChild(primaryRing);

        var secondaryRingMaterial = CreateEnergyMaterial(profile.Secondary, 1.9f);
        var secondaryRing = CreateRing("SecondaryShockwave", .62f, .72f, secondaryRingMaterial);
        secondaryRing.Position = new Vector3(0, .11f, 0);
        secondaryRing.Rotation = new Vector3(0, .42f, 0);
        secondaryRing.Scale = Vector3.One * .12f;
        _effectRoot.AddChild(secondaryRing);

        var light = new OmniLight3D
        {
            Name = "TransformationAuraLight",
            Position = new Vector3(0, 1.25f, 0),
            LightColor = profile.Aura,
            LightEnergy = 0f,
            OmniRange = 8.5f,
            ShadowEnabled = false
        };
        _effectRoot.AddChild(light);

        GpuParticles3D particles = CreateBurstParticles(profile);
        particles.Name = "TransformationEnergyParticles";
        particles.Position = new Vector3(0, 1.05f, 0);
        _effectRoot.AddChild(particles);
        particles.Restart();

        // A second, softer orbiting ring gives each transformation a recognisable
        // visual signature without adding a large real-time shadow or overdraw cost.
        var orbit = CreateRing("OrbitingEnergyArc", .70f, .76f, secondaryRingMaterial.Duplicate() as StandardMaterial3D);
        orbit.Position = new Vector3(0, 1.05f, 0);
        orbit.Rotation = new Vector3(Mathf.Pi * .5f, 0, .22f);
        orbit.Scale = Vector3.One * .12f;
        _effectRoot.AddChild(orbit);

        _effectRoot.SetMeta("core", core);
        _effectRoot.SetMeta("primary_ring", primaryRing);
        _effectRoot.SetMeta("secondary_ring", secondaryRing);
        _effectRoot.SetMeta("orbit", orbit);
        _effectRoot.SetMeta("light", light);
        _effectRoot.SetMeta("particles", particles);
    }

    private static MeshInstance3D CreateRing(
        string name,
        float innerRadius,
        float outerRadius,
        StandardMaterial3D? material)
    {
        var mesh = new TorusMesh
        {
            InnerRadius = innerRadius,
            OuterRadius = outerRadius,
            RingSegments = 12,
            Rings = 48
        };
        return new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material
        };
    }

    private static StandardMaterial3D CreateEnergyMaterial(Color color, float energy)
    {
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = new Color(color.R, color.G, color.B, .82f),
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = energy
        };
    }

    private static GpuParticles3D CreateBurstParticles(FormCinematicProfile profile)
    {
        var process = new ParticleProcessMaterial
        {
            Direction = Vector3.Up,
            Spread = 180f,
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = .42f,
            Gravity = new Vector3(0, .7f, 0),
            InitialVelocityMin = .65f,
            InitialVelocityMax = 3.1f,
            ScaleMin = .035f,
            ScaleMax = .105f,
            OrbitVelocityMin = -.65f,
            OrbitVelocityMax = .65f,
            Color = profile.Aura
        };

        var particleMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoColor = profile.Aura,
            EmissionEnabled = true,
            Emission = profile.Aura,
            EmissionEnergyMultiplier = 1.5f
        };

        var particleMesh = new SphereMesh
        {
            Radius = .075f,
            Height = .15f,
            RadialSegments = 8,
            Rings = 4,
            Material = particleMaterial
        };

        var particles = new GpuParticles3D
        {
            Amount = profile.ParticleCount,
            Lifetime = 1.35f,
            Explosiveness = .94f,
            OneShot = true,
            Emitting = false,
            LocalCoords = true,
            ProcessMaterial = process,
            DrawPasses = 1
        };
        particles.SetDrawPassMesh(0, particleMesh);
        return particles;
    }

private void BuildSubtitlePresentation(FormCinematicProfile profile)
    {
        if (!TransformationDialogueCatalog.Validate(out string failure))
        {
            GD.PushError("[EOTR][CINEMATIC] Transformation subtitle catalog rejected: " + failure);
            return;
        }

        _subtitleLayer = new CanvasLayer
        {
            Name = "TransformationSubtitleLayer",
            Layer = 80,
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(_subtitleLayer);

        var root = new Control
        {
            Name = "TransformationSubtitleSafeArea",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Always
        };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _subtitleLayer.AddChild(root);

        _subtitlePanel = new PanelContainer
        {
            Name = "TransformationSubtitlePanel",
            AnchorLeft = .10f,
            AnchorRight = .90f,
            AnchorTop = .785f,
            AnchorBottom = .955f,
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Always
        };
        var panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(.012f, .025f, .055f, .91f),
            BorderColor = new Color(profile.Aura.R, profile.Aura.G, profile.Aura.B, .82f)
        };
        panelStyle.SetBorderWidthAll(1);
        panelStyle.SetCornerRadiusAll(12);
        panelStyle.ContentMarginLeft = 18;
        panelStyle.ContentMarginRight = 18;
        panelStyle.ContentMarginTop = 8;
        panelStyle.ContentMarginBottom = 8;
        _subtitlePanel.AddThemeStyleboxOverride("panel", panelStyle);
        root.AddChild(_subtitlePanel);

        var column = new VBoxContainer
        {
            Name = "TransformationSubtitleStack",
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        column.AddThemeConstantOverride("separation", 3);
        _subtitlePanel.AddChild(column);

        _subtitleSpeaker = new Label
        {
            Name = "TransformationSubtitleSpeaker",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _subtitleSpeaker.AddThemeFontSizeOverride("font_size", 15);
        _subtitleSpeaker.AddThemeColorOverride("font_color", profile.Aura.Lightened(.18f));
        column.AddChild(_subtitleSpeaker);

        _subtitleText = new Label
        {
            Name = "TransformationSubtitleLine",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _subtitleText.AddThemeFontSizeOverride("font_size", 19);
        _subtitleText.AddThemeColorOverride("font_color", new Color(.96f, .98f, 1f));
        column.AddChild(_subtitleText);

        LocaleService.Instance.LanguageChanged += OnSubtitleLanguageChanged;
        LocaleService.Instance.ApplyDirection(root);
        PlaySubtitleSequence(profile);
    }

private void PlaySubtitleSequence(FormCinematicProfile profile)
    {
        if (_subtitlePanel is null)
            return;

        IReadOnlyList<TransformationSubtitleLine> lines =
            TransformationDialogueCatalog.GetLines(profile.FormId);
        _subtitleTimeline = CreateTween().BindNode(this);
        float elapsed = 0f;

        for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
        {
            TransformationSubtitleLine line = lines[lineIndex];
            string facialExpression = ResolveSubtitleFacialExpression(profile.FormId, lineIndex);
            float gap = Math.Max(0f, line.StartSeconds - elapsed);
            if (gap > .01f)
                _subtitleTimeline.TweenInterval(gap);

            _subtitleTimeline.TweenCallback(Callable.From(() => SetSubtitleLine(line, facialExpression)));
            _subtitleTimeline.TweenProperty(
                _subtitlePanel, new NodePath("modulate:a"), 1f, .16f)
                .SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.Out);
            _subtitleTimeline.TweenInterval(line.HoldSeconds);
            _subtitleTimeline.TweenProperty(
                _subtitlePanel, new NodePath("modulate:a"), 0f, .18f)
                .SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.In);
            elapsed = line.StartSeconds + line.HoldSeconds + .34f;
        }

        _subtitleTimeline.TweenCallback(Callable.From(() => ClearSubtitleOverlay(stopTimeline: false)));
    }

private void SetSubtitleLine(TransformationSubtitleLine line, string facialExpression)
    {
        _activeSubtitleLine = line;
        OnSubtitleLanguageChanged();
        if (!string.IsNullOrEmpty(facialExpression))
            _playFacialExpression?.Invoke(facialExpression);
    }

    private static string ResolveSubtitleFacialExpression(string formId, int lineIndex) =>
        (formId, lineIndex) switch
        {
            ("rift_awakening", 0) => "Facial_Surprise",
            ("wildheart_ascension", 1) => "Facial_Surprise",
            ("astral_ascendant", 0) => "Facial_Surprise",
            ("rift_sovereign", 1) => "Facial_Anger",
            ("rift_sovereign", 2) => "Facial_Anger",
            _ => ""
        };

private void OnSubtitleLanguageChanged()
    {
        if (_activeSubtitleLine is not TransformationSubtitleLine line ||
            _subtitleSpeaker is null || _subtitleText is null ||
            !GodotObject.IsInstanceValid(_subtitleSpeaker) ||
            !GodotObject.IsInstanceValid(_subtitleText))
            return;

        bool english = !LocaleService.Instance.IsRtl;
        _subtitleSpeaker.Text = english ? line.SpeakerEnglish : line.SpeakerArabic;
        _subtitleText.Text = english ? line.TextEnglish : line.TextArabic;
        if (_subtitlePanel is not null && GodotObject.IsInstanceValid(_subtitlePanel))
            LocaleService.Instance.ApplyDirection(_subtitlePanel);
    }

private void ClearSubtitleOverlay(bool stopTimeline = true)
    {
        if (stopTimeline && _subtitleTimeline is not null && _subtitleTimeline.IsRunning())
            _subtitleTimeline.Kill();
        _subtitleTimeline = null;
        _activeSubtitleLine = null;

        if (LocaleService.Instance is not null &&
            GodotObject.IsInstanceValid(LocaleService.Instance))
            LocaleService.Instance.LanguageChanged -= OnSubtitleLanguageChanged;

        if (_subtitleLayer is not null && GodotObject.IsInstanceValid(_subtitleLayer))
            _subtitleLayer.QueueFree();
        _subtitleLayer = null;
        _subtitlePanel = null;
        _subtitleSpeaker = null;
        _subtitleText = null;
        _playFacialExpression = null;
    }

    private void RunCameraAndEnergyChoreography(FormCinematicProfile profile)
    {
        if (_effectRoot is null || _cameraPivot is null || _camera is null)
            return;

        Node3D core = (Node3D)_effectRoot.GetMeta("core").AsGodotObject();
        Node3D primaryRing = (Node3D)_effectRoot.GetMeta("primary_ring").AsGodotObject();
        Node3D secondaryRing = (Node3D)_effectRoot.GetMeta("secondary_ring").AsGodotObject();
        Node3D orbit = (Node3D)_effectRoot.GetMeta("orbit").AsGodotObject();
        OmniLight3D light = (OmniLight3D)_effectRoot.GetMeta("light").AsGodotObject();

        _timeline = GetTree().CreateTween().BindNode(this);
        _timeline.SetParallel(true)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);

        _timeline.TweenProperty(
            _cameraPivot, new NodePath("rotation"),
            _originalCameraRotation + new Vector3(0, profile.CameraOrbitRadians, 0), .88f);
        _timeline.TweenProperty(_camera, new NodePath("fov"), profile.CameraFov, .72f);
        _timeline.TweenProperty(core, new NodePath("scale"), Vector3.One * 2.8f, .62f);
        _timeline.TweenProperty(primaryRing, new NodePath("scale"),
            new Vector3(profile.RingScale, .12f, profile.RingScale), 1.14f);
        _timeline.TweenProperty(orbit, new NodePath("scale"),
            new Vector3(2.8f, .12f, 2.8f), .92f);
        _timeline.TweenProperty(orbit, new NodePath("rotation:y"),
            profile.CameraOrbitRadians * 1.4f, 1.28f);
        _timeline.TweenProperty(light, new NodePath("light_energy"), profile.LightEnergy, .34f);

        _timeline.Chain().TweenInterval(profile.RevealDelay);
        _timeline.TweenCallback(Callable.From(RevealForm));

        _timeline.TweenInterval(.46f);
        _timeline.SetParallel(true)
            .SetTrans(Tween.TransitionType.Expo)
            .SetEase(Tween.EaseType.Out);
        _timeline.TweenProperty(secondaryRing, new NodePath("scale"),
            new Vector3(profile.RingScale * 1.14f, .08f, profile.RingScale * 1.14f), .72f);
        _timeline.TweenProperty(core, new NodePath("scale"), Vector3.One * .05f, .52f);
        _timeline.TweenProperty(light, new NodePath("light_energy"), 0f, 1.04f);

        _timeline.Chain().TweenInterval(.38f);
        // The original imported exit animation begins while the camera returns
        // home. The owner keeps the action lock until this final beat completes.
        _timeline.TweenCallback(Callable.From(() => _onExit?.Invoke()));
        _timeline.SetParallel(true)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        _timeline.TweenProperty(
            _cameraPivot, new NodePath("rotation"), _originalCameraRotation, _exitDuration);
        _timeline.TweenProperty(
            _camera, new NodePath("fov"), _originalCameraFov, _exitDuration);
        _timeline.Chain().TweenCallback(Callable.From(Complete));
    }

    private void RevealForm()
    {
        if (!_running || _revealed)
            return;
        _revealed = true;
        _onReveal?.Invoke();
    }

    private void Complete()
    {
        ClearSubtitleOverlay();
        if (!_running)
            return;

        Action? finish = _onFinished;
        RestoreCamera();
        ClearEffect();
        _running = false;
        _onReveal = null;
        _onExit = null;
        _onFinished = null;
        ActiveFormId = "";
        finish?.Invoke();
    }

    private void CancelAndRestore()
    {
        ClearSubtitleOverlay();
        if (_timeline is not null && _timeline.IsRunning())
            _timeline.Kill();
        RestoreCamera();
        ClearEffect();
        _running = false;
        _onReveal = null;
        _onFinished = null;
        ActiveFormId = "";
    }

    private void RestoreCamera()
    {
        if (_cameraPivot is not null && GodotObject.IsInstanceValid(_cameraPivot))
            _cameraPivot.Rotation = _originalCameraRotation;
        if (_camera is not null && GodotObject.IsInstanceValid(_camera))
            _camera.Fov = _originalCameraFov;
        _cameraPivot = null;
        _camera = null;
    }

    private void ClearEffect()
    {
        if (_effectRoot is not null && GodotObject.IsInstanceValid(_effectRoot))
            _effectRoot.QueueFree();
        _effectRoot = null;
    }

    public override void _ExitTree()
    {
        CancelAndRestore();
    }
}
