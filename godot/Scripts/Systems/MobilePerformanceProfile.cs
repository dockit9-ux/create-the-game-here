using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Applies the four saved Android quality tiers to Godot's Mobile renderer.
/// The tiers are explicit resource budgets, not promises of a particular FPS.
/// Device profiling remains the authority for sustainable quality on each phone.
/// </summary>
public partial class MobilePerformanceProfile : Node
{
    public static MobilePerformanceProfile Instance { get; private set; } = null!;

    private const double DrsWindowSeconds = 2.0;
    private const double DrsSlowFrameThreshold = 1.20;
    private const float DrsStepDown = .05f;
    private const float DrsStepUp = .025f;

    private Viewport? _rootViewport;
    private float _configuredScale = 1f;
    private float _runtimeScale = 1f;
    private float _minimumScale = .62f;
    private string _appliedPreset = "";
    private bool _drsInitialized;
    private double _drsWindowClock;
    private double _drsCooldown;
    private double _stableHeadroomClock;
    private double _cpuProcessTimeSum;
    private int _drsWindowFrames;
    private int _drsSlowFrames;

    public float DynamicResolutionScale => _runtimeScale;
    public float MissedFrameRatio { get; private set; }
    public bool AdaptiveResolutionAvailable => OS.HasFeature("android");

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        GameState.Instance.SettingsChanged += Apply;
        Apply();
    }

    public static string NormalizePreset(string preset) =>
        preset?.Trim().ToLowerInvariant() switch
        {
            "performance" or "low" => "low",
            "balanced" or "medium" => "medium",
            "high" => "high",
            "ultra" => "ultra",
            _ => ""
        };

    public static bool ConfigurePreset(GameState state, string preset)
    {
        if (state is null)
            return false;

        string normalized = NormalizePreset(preset);
        if (string.IsNullOrEmpty(normalized))
            return false;

        state.QualityPreset = normalized;
        switch (normalized)
        {
            case "low":
                state.RenderScale = .68f;
                state.LodDetailScale = .78f;
                state.ShadowsEnabled = false;
                state.ShadowQuality = 0;
                state.ShadowDistance = 20f;
                state.AntiAliasingMode = 0;
                state.TextureMipmapBias = .85f;
                state.AnisotropicFilteringLevel = 1;
                break;

            case "medium":
                state.RenderScale = .82f;
                state.LodDetailScale = 1f;
                state.ShadowsEnabled = true;
                state.ShadowQuality = 1;
                state.ShadowDistance = 38f;
                state.AntiAliasingMode = 1;
                state.TextureMipmapBias = .25f;
                state.AnisotropicFilteringLevel = 2;
                break;

            case "high":
                state.RenderScale = .94f;
                state.LodDetailScale = 1.22f;
                state.ShadowsEnabled = true;
                state.ShadowQuality = 1;
                state.ShadowDistance = 58f;
                state.AntiAliasingMode = 2;
                state.TextureMipmapBias = 0f;
                state.AnisotropicFilteringLevel = 3;
                break;

            case "ultra":
                state.RenderScale = 1f;
                state.LodDetailScale = 1.35f;
                state.ShadowsEnabled = true;
                state.ShadowQuality = 2;
                state.ShadowDistance = 72f;
                state.AntiAliasingMode = 3;
                state.TextureMipmapBias = -.25f;
                state.AnisotropicFilteringLevel = 4;
                break;
        }

        // The graphics tier does not silently override the owner's FPS limit.
        if (state.TargetFrameRate is not (30 or 60 or 90 or 120))
            state.TargetFrameRate = 60;
        return true;
    }

    public void Apply()
    {
        if (!IsInsideTree() || GameState.Instance is null)
            return;

        GameState state = GameState.Instance;
        string preset = NormalizePreset(state.QualityPreset);
        if (string.IsNullOrEmpty(preset))
        {
            preset = "medium";
            state.QualityPreset = preset;
        }

        int targetFps = state.TargetFrameRate is 30 or 60 or 90 or 120
            ? state.TargetFrameRate
            : 60;
        Engine.MaxFps = targetFps;

        float scale = Math.Clamp(state.RenderScale, .55f, 1f);
        scale = preset switch
        {
            "low" => Math.Min(scale, .72f),
            "medium" => Math.Min(scale, .88f),
            "high" => Math.Min(scale, .97f),
            _ => scale
        };

        float minimumScale = preset switch
        {
            "low" => .55f,
            "medium" => .62f,
            "high" => .68f,
            _ => .72f
        };
        bool profileChanged = !_drsInitialized ||
            !string.Equals(_appliedPreset, preset, StringComparison.Ordinal) ||
            Math.Abs(scale - _configuredScale) > .001f;

        _configuredScale = scale;
        _minimumScale = Math.Min(minimumScale, _configuredScale);
        if (profileChanged)
            _runtimeScale = _configuredScale;
        else
            _runtimeScale = Math.Clamp(_runtimeScale, _minimumScale, _configuredScale);

        _appliedPreset = preset;
        _drsInitialized = true;
        Viewport viewport = GetTree().Root.GetViewport();
        _rootViewport = viewport;

        // Godot 4.8's built-in FSR1/FSR2 modes are Forward+-only. This Android
        // project deliberately stays on the Mobile renderer, so DRS uses its
        // supported bilinear path rather than silently enabling an unsupported mode.
        _rootViewport.Set("scaling_3d_mode", 0);
        _rootViewport.Scaling3DScale = _runtimeScale;

        int antiAliasingMode = Math.Clamp(state.AntiAliasingMode, 0, 5);
        int msaa = antiAliasingMode switch
        {
            1 => 1, // 2x MSAA
            2 => 2, // 4x MSAA
            3 => 3, // 8x MSAA
            _ => 0
        };
        int screenSpaceAa = antiAliasingMode switch
        {
            4 => 1, // FXAA
            5 => 2, // SMAA
            _ => 0
        };

        viewport.Set("msaa_3d", msaa);
        viewport.Set("screen_space_aa", screenSpaceAa);
        viewport.Set("texture_mipmap_bias", Math.Clamp(state.TextureMipmapBias, -.5f, 2f));
        viewport.Set("anisotropic_filtering_level",
            Math.Clamp(state.AnisotropicFilteringLevel, 0, 4));

        foreach (Node node in GetTree().GetNodesInGroup("world_sun"))
        {
            if (node is not DirectionalLight3D sun)
                continue;

            sun.ShadowEnabled = state.ShadowsEnabled && state.ShadowQuality > 0;
            sun.DirectionalShadowMaxDistance = Math.Clamp(state.ShadowDistance, 8f, 100f);
            float shadowDistanceCap = preset switch
            {
                "medium" => 38f,
                "high" => 58f,
                "ultra" => 72f,
                _ => 20f
            };
            sun.DirectionalShadowMaxDistance = Math.Clamp(
                state.ShadowDistance, 8f, shadowDistanceCap);
            sun.DirectionalShadowMode = state.ShadowQuality switch
            {
                <= 0 => DirectionalLight3D.ShadowMode.Orthogonal,
                1 => DirectionalLight3D.ShadowMode.Parallel2Splits,
                _ => DirectionalLight3D.ShadowMode.Parallel4Splits
            };
            // Near-camera detail is allocated first; far cascades cover the
            // authored landmark silhouette without PC-only shadow features.
            sun.DirectionalShadowSplit1 = .10f;
            sun.DirectionalShadowSplit2 = .24f;
            sun.DirectionalShadowSplit3 = .52f;
            sun.DirectionalShadowFadeStart = preset switch
            {
                "ultra" => .88f,
                "high" => .84f,
                _ => .78f
            };
            sun.DirectionalShadowBlendSplits = false;
            sun.DirectionalShadowPancakeSize = 14f;
            sun.ShadowBias = state.ShadowQuality >= 2 ? .035f : .045f;
            sun.ShadowNormalBias = state.ShadowQuality >= 2 ? 1.25f : 1.5f;
        }

        // Mobile renderer has a lower HDR range. Glow threshold and intensity
        // are tuned for that path instead of copying Forward+ desktop defaults.
        foreach (Node node in GetTree().GetNodesInGroup("world_environment"))
        {
            if (node is not WorldEnvironment worldEnvironment ||
                worldEnvironment.Environment is not Godot.Environment environment)
                continue;

            environment.TonemapMode = Godot.Environment.ToneMapper.Aces;
            environment.GlowEnabled = preset != "low";
            environment.GlowHdrThreshold = .9f;
            environment.GlowIntensity = 1.5f;
            environment.GlowBloom = preset switch
            {
                "medium" => .018f,
                "high" => .032f,
                "ultra" => .048f,
                _ => 0f
            };
        }

        // Reflection probes are captured once per authored region. Keep them
        // available from Medium upward; Low removes their GPU cost completely.
        bool reflectionsEnabled = preset != "low";
        foreach (Node node in GetTree().GetNodesInGroup("world_reflection_probe"))
        {
            if (node is ReflectionProbe probe)
                probe.Visible = reflectionsEnabled;
        }

        GD.Print(
            $"[EOTR] Android quality applied: {preset}, scale={viewport.Scaling3DScale:0.00}, " +
            $"fps cap={targetFps}, msaa={msaa}, screenAA={screenSpaceAa}, " +
            $"anisotropy={state.AnisotropicFilteringLevel}, shadows={state.ShadowsEnabled}.");
    }

    public override void _Process(double delta)
    {
        if (!AdaptiveResolutionAvailable || !_drsInitialized ||
            !double.IsFinite(delta) || delta <= 0 ||
            _rootViewport is null || !GodotObject.IsInstanceValid(_rootViewport))
            return;

        int targetFps = GameState.Instance.TargetFrameRate is 30 or 60 or 90 or 120
            ? GameState.Instance.TargetFrameRate
            : 60;
        double frameBudget = 1.0 / targetFps;
        double frameTime = delta;

        _drsWindowClock += frameTime;
        _drsWindowFrames++;
        if (frameTime > frameBudget * DrsSlowFrameThreshold)
            _drsSlowFrames++;

        double processSeconds = Performance.GetMonitor(Performance.Monitor.TimeProcess);
        if (double.IsFinite(processSeconds) && processSeconds > 0)
            _cpuProcessTimeSum += processSeconds;

        if (_drsWindowClock < DrsWindowSeconds)
            return;

        MissedFrameRatio = _drsWindowFrames > 0
            ? (float)_drsSlowFrames / _drsWindowFrames
            : 0f;
        double averageCpuProcess = _drsWindowFrames > 0
            ? _cpuProcessTimeSum / _drsWindowFrames
            : 0;
        double budgetCpuRatio = averageCpuProcess / frameBudget;

        _drsCooldown = Math.Max(0, _drsCooldown - _drsWindowClock);
        bool gpuPressureLikely = budgetCpuRatio < .70;
        bool cpuHeadroomAvailable = budgetCpuRatio < .42;

        if (MissedFrameRatio >= .12f && gpuPressureLikely &&
            _runtimeScale > _minimumScale + .001f && _drsCooldown <= 0)
        {
            _runtimeScale = Math.Max(_minimumScale, _runtimeScale - DrsStepDown);
            _rootViewport.Scaling3DScale = _runtimeScale;
            _drsCooldown = 3.0;
            _stableHeadroomClock = 0;
            GD.Print($"[EOTR][DRS] GPU-bound frame misses detected; 3D scale lowered to {_runtimeScale:0.00}.");
        }
        else if (MissedFrameRatio <= .01f && cpuHeadroomAvailable &&
            _runtimeScale < _configuredScale - .001f)
        {
            _stableHeadroomClock += _drsWindowClock;
            if (_stableHeadroomClock >= 8.0 && _drsCooldown <= 0)
            {
                _runtimeScale = Math.Min(_configuredScale, _runtimeScale + DrsStepUp);
                _rootViewport.Scaling3DScale = _runtimeScale;
                _drsCooldown = 4.0;
                _stableHeadroomClock = 0;
                GD.Print($"[EOTR][DRS] Sustained frame headroom; 3D scale restored to {_runtimeScale:0.00}.");
            }
        }
        else
        {
            _stableHeadroomClock = 0;
        }

        _drsWindowClock = 0;
        _drsWindowFrames = 0;
        _drsSlowFrames = 0;
        _cpuProcessTimeSum = 0;
    }

    public override void _ExitTree()
    {
        _rootViewport = null;
        if (GameState.Instance is not null && GodotObject.IsInstanceValid(GameState.Instance))
            GameState.Instance.SettingsChanged -= Apply;
        if (Instance == this)
            Instance = null!;
    }
}
