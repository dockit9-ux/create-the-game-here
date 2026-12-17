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
                state.SoftParticles = false;
                break;

            case "balanced":
                state.RenderScale = .85f;
                state.LodDetailScale = 1f;
                state.ShadowsEnabled = true;
                state.ShadowQuality = 1;
                state.ShadowDistance = 38f;
                state.SoftParticles = true;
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
            GameState.Instance.SettingsChanged -= Apply;
        if (Instance == this) Instance = null!;
    }
}
