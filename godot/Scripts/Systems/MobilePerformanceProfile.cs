using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Applies the saved Android quality profile to real Godot rendering settings.
/// No FPS guarantee is made; target performance must be measured on the device.
/// </summary>
public partial class MobilePerformanceProfile : Node
{
    public static MobilePerformanceProfile Instance { get; private set; } = null!;

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        GameState.Instance.StateChanged += Apply;
        Apply();
    }

    public void Apply()
    {
        if (!IsInsideTree() || GameState.Instance is null) return;
        GameState state = GameState.Instance;

        int targetFps = state.TargetFrameRate is 30 or 60 or 90 or 120
            ? state.TargetFrameRate : 60;
        Engine.MaxFps = targetFps;

        float scale = state.RenderScale;
        if (state.QualityPreset == "performance")
            scale = Math.Min(scale, .72f);
        else if (state.QualityPreset == "balanced")
            scale = Math.Min(scale, .88f);
        else
            scale = Math.Clamp(scale, .75f, 1f);

        Viewport viewport = GetTree().Root.GetViewport();
        viewport.Scaling3DScale = Math.Clamp(scale, .55f, 1f);

        foreach (Node node in GetTree().GetNodesInGroup("world_sun"))
        {
            if (node is not DirectionalLight3D sun) continue;
            sun.ShadowEnabled = state.ShadowsEnabled && state.ShadowQuality > 0;
            sun.DirectionalShadowMaxDistance = Math.Clamp(state.ShadowDistance, 8f, 100f);
            sun.DirectionalShadowMode = state.ShadowQuality >= 2
                ? DirectionalLight3D.ShadowMode.Parallel2Splits
                : DirectionalLight3D.ShadowMode.Orthogonal;
        }

        GD.Print($"[EOTR] Android quality applied: {state.QualityPreset}, scale={viewport.Scaling3DScale:0.00}, fps target={targetFps}, shadows={state.ShadowsEnabled}");
    }

    public override void _ExitTree()
    {
        if (GameState.Instance is not null && GodotObject.IsInstanceValid(GameState.Instance))
            GameState.Instance.StateChanged -= Apply;
        if (Instance == this) Instance = null!;
    }
}
