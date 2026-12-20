using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Applies saved Android graphics settings and a conservative frame-time driven
/// resolution governor for Godot's Mobile renderer. This is a heuristic, not a
/// GPU timer or a promise of stable 60 FPS; final tuning requires device profiling.
/// </summary>
public partial class MobilePerformanceProfile : Node
{
    private const double SampleIntervalSeconds = 0.5;
    private const int DownscaleSamplesRequired = 2;
    private const int RecoverySamplesRequired = 6;
    private const float DownscaleStep = 0.035f;
    private const float RecoveryStep = 0.0125f;
    private const float MinimumRenderScale = 0.55f;

    public static MobilePerformanceProfile Instance { get; private set; } = null!;

    private double _sampleAccumulator;
    private int _overBudgetSamples;
    private int _headroomSamples;
    private float _effectiveScale = -1f;
    private float _lastBaseScale = -1f;
    private string _lastPreset = "";

    public float EffectiveRenderScale => _effectiveScale;
    public bool IsAdaptiveResolutionActive =>
        IsInsideTree() &&
        GameState.Instance is not null &&
        GodotObject.IsInstanceValid(GameState.Instance) &&
        GameState.Instance.AdaptiveResolutionEnabled;

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        GameState.Instance.SettingsChanged += Apply;
        Apply();
    }

    public static bool ConfigurePreset(GameState state, string preset)
    {
        if (state is null || preset is not ("performance" or "balanced" or "high"))
            return false;

        state.QualityPreset = preset;
        switch (preset)
        {
            case "performance":
                state.RenderScale = .70f;
                state.LodDetailScale = .80f;
                state.ShadowsEnabled = false;
                state.ShadowQuality = 0;
                state.ShadowDistance = 20f;
                break;

            case "balanced":
                state.RenderScale = .85f;
                state.LodDetailScale = 1f;
                state.ShadowsEnabled = true;
                state.ShadowQuality = 1;
                state.ShadowDistance = 38f;
                break;

            case "high":
                state.RenderScale = .98f;
                state.LodDetailScale = 1.25f;
                state.ShadowsEnabled = true;
                state.ShadowQuality = 2;
                state.ShadowDistance = 58f;
                state.SoftParticles = true;
                break;
        }

        // The preset controls visual cost, not the user's explicit FPS cap.
        if (state.TargetFrameRate is not (30 or 60 or 90 or 120))
            state.TargetFrameRate = 60;
        return true;
    }

    /// <summary>
    /// Pure governor step for deterministic regression tests. Downscale only when
    /// total frame time is over budget and physics is not the dominant measured cost.
    /// Recovery is deliberately slower to prevent resolution oscillation.
    /// </summary>
    public static bool HasRenderProfileChanged(
        string previousPreset,
        float previousBaseScale,
        string currentPreset,
        float currentBaseScale) =>
        !string.Equals(previousPreset, currentPreset, StringComparison.Ordinal) ||
        !float.IsFinite(previousBaseScale) ||
        !float.IsFinite(currentBaseScale) ||
        Math.Abs(previousBaseScale - currentBaseScale) >= .001f;

    public static float EvaluateAdaptiveRenderScale(
        float currentScale,
        float presetScale,
        float frameMilliseconds,
        float physicsMilliseconds,
        int targetFrameRate)
    {
        float ceiling = Math.Clamp(presetScale, MinimumRenderScale, 1f);
        float current = Math.Clamp(currentScale, MinimumRenderScale, ceiling);
        if (targetFrameRate is not (30 or 60 or 90 or 120) ||
            !float.IsFinite(frameMilliseconds) ||
            !float.IsFinite(physicsMilliseconds) ||
            frameMilliseconds <= 0f ||
            physicsMilliseconds < 0f)
            return current;

        float frameBudgetMs = 1000f / targetFrameRate;
        bool physicsBound = physicsMilliseconds >= frameBudgetMs * .58f;

        if (frameMilliseconds > frameBudgetMs * 1.08f && !physicsBound)
            return Math.Max(MinimumRenderScale, current - DownscaleStep);

        if (frameMilliseconds < frameBudgetMs * .78f &&
            physicsMilliseconds < frameBudgetMs * .30f)
            return Math.Min(ceiling, current + RecoveryStep);

        return current;
    }

    public override void _Process(double delta)
    {
        if (!IsAdaptiveResolutionActive)
        {
            if (_effectiveScale > 0f)
            {
                float baseScale = GetBaseRenderScale(GameState.Instance);
                if (Math.Abs(_effectiveScale - baseScale) > .001f)
                {
                    _effectiveScale = baseScale;
                    _overBudgetSamples = 0;
                    _headroomSamples = 0;
                    Apply();
                }
            }
            return;
        }

        _sampleAccumulator += delta;
        if (_sampleAccumulator < SampleIntervalSeconds)
            return;
        _sampleAccumulator = 0;

        GameState state = GameState.Instance;
        int targetFps = state.TargetFrameRate is 30 or 60 or 90 or 120
            ? state.TargetFrameRate : 60;
        double frameSeconds = Performance.GetMonitor(Performance.Monitor.TimeProcess);
        double physicsSeconds = Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess);
        if (!double.IsFinite(frameSeconds) || !double.IsFinite(physicsSeconds) ||
            frameSeconds <= 0.0 || physicsSeconds < 0.0)
            return;

        float frameMs = (float)(frameSeconds * 1000.0);
        float physicsMs = (float)(physicsSeconds * 1000.0);
        float budgetMs = 1000f / targetFps;
        bool overBudget = frameMs > budgetMs * 1.08f &&
            physicsMs < budgetMs * .58f;
        bool hasHeadroom = frameMs < budgetMs * .78f &&
            physicsMs < budgetMs * .30f;

        if (overBudget)
        {
            _overBudgetSamples++;
            _headroomSamples = 0;
        }
        else if (hasHeadroom)
        {
            _headroomSamples++;
            _overBudgetSamples = 0;
        }
        else
        {
            _overBudgetSamples = Math.Max(0, _overBudgetSamples - 1);
            _headroomSamples = 0;
        }

        if (_overBudgetSamples >= DownscaleSamplesRequired ||
            _headroomSamples >= RecoverySamplesRequired)
        {
            float baseScale = GetBaseRenderScale(state);
            float nextScale = EvaluateAdaptiveRenderScale(
                _effectiveScale, baseScale, frameMs, physicsMs, targetFps);
            _overBudgetSamples = 0;
            _headroomSamples = 0;

            if (Math.Abs(nextScale - _effectiveScale) >= .001f)
            {
                _effectiveScale = nextScale;
                Apply();
            }
        }
    }

    public void Apply()
    {
        if (!IsInsideTree() || GameState.Instance is null ||
            !GodotObject.IsInstanceValid(GameState.Instance))
            return;

        GameState state = GameState.Instance;
        int targetFps = state.TargetFrameRate is 30 or 60 or 90 or 120
            ? state.TargetFrameRate : 60;
        Engine.MaxFps = targetFps;

        float baseScale = GetBaseRenderScale(state);
        if (HasRenderProfileChanged(_lastPreset, _lastBaseScale,
                state.QualityPreset, baseScale) || _effectiveScale < 0f)
        {
            _effectiveScale = baseScale;
            _overBudgetSamples = 0;
            _headroomSamples = 0;
        }
        else
        {
            _effectiveScale = Math.Clamp(_effectiveScale, MinimumRenderScale, baseScale);
        }

        _lastPreset = state.QualityPreset;
        _lastBaseScale = baseScale;

        if (!state.AdaptiveResolutionEnabled)
            _effectiveScale = baseScale;

        Viewport viewport = GetTree().Root.GetViewport();
        viewport.Scaling3DScale = _effectiveScale;

        foreach (Node node in GetTree().GetNodesInGroup("world_sun"))
        {
            if (node is not DirectionalLight3D sun) continue;
            sun.ShadowEnabled = state.ShadowsEnabled && state.ShadowQuality > 0;
            sun.DirectionalShadowMaxDistance = Math.Clamp(state.ShadowDistance, 8f, 100f);
            sun.DirectionalShadowMode = state.ShadowQuality >= 1
                ? DirectionalLight3D.ShadowMode.Parallel2Splits
                : DirectionalLight3D.ShadowMode.Orthogonal;
            sun.DirectionalShadowFadeStart = state.ShadowQuality >= 2 ? .82f : .72f;
            sun.DirectionalShadowSplit1 = state.ShadowQuality >= 2 ? .14f : .20f;
            sun.DirectionalShadowBlendSplits = false;
            sun.DirectionalShadowPancakeSize = 20f;
            sun.ShadowBias = state.ShadowQuality >= 2 ? .035f : .05f;
            sun.ShadowNormalBias = state.ShadowQuality >= 2 ? 1.35f : 1.65f;
        }

        GD.Print(
            $"[EOTR] Android quality applied: {state.QualityPreset}, " +
            $"scale={viewport.Scaling3DScale:0.00}, fps target={targetFps}, " +
            $"adaptive={state.AdaptiveResolutionEnabled}, shadows={state.ShadowsEnabled}");
    }

    private static float GetBaseRenderScale(GameState state)
    {
        float scale = state.RenderScale;
        if (state.QualityPreset == "performance")
            scale = Math.Min(scale, .72f);
        else if (state.QualityPreset == "balanced")
            scale = Math.Min(scale, .88f);
        else
            scale = Math.Clamp(scale, .75f, 1f);
        return Math.Clamp(scale, MinimumRenderScale, 1f);
    }

    public override void _ExitTree()
    {
        if (GameState.Instance is not null && GodotObject.IsInstanceValid(GameState.Instance))
            GameState.Instance.SettingsChanged -= Apply;
        if (Instance == this) Instance = null!;
    }
}
