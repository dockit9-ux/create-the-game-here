using Godot;

namespace EchoesOfTheRift.Editor;

/// <summary>
/// Godot equivalent of Unity MobileInputProjectSetup and MobileUrpProjectSetup.
/// Validates the actual Godot project settings and InputMap rather than assuming
/// that a copied Unity build-profile setting has a Godot equivalent.
/// </summary>
public static class MobileProjectConfigurationValidator
{
    private static readonly string[] RequiredActions =
    [
        "move_left", "move_right", "move_forward", "move_back",
        "jump", "sprint", "attack_light", "attack_heavy", "dodge",
        "block", "interact", "transform", "ability_primary",
        "ability_secondary", "lock_on"
    ];

    public static string[] GetIssues()
    {
        var issues = new List<string>();

        CheckStringSetting(
            "rendering/renderer/rendering_method",
            "mobile",
            issues,
            "The active rendering method must be Mobile.");
        CheckStringSetting(
            "rendering/renderer/rendering_method.mobile",
            "mobile",
            issues,
            "The Android mobile renderer override must be Mobile.");

        CheckStringSetting(
            "physics/3d/physics_engine",
            "Jolt Physics",
            issues,
            "Jolt Physics must be the active 3D physics engine.");

        CheckIntegerSetting(
            "physics/common/physics_ticks_per_second",
            60,
            issues,
            "The fixed physics tick must be 60 Hz.");

        if (!GetBoolSetting("physics/common/physics_interpolation"))
            issues.Add("Physics interpolation is not enabled.");

        if (!GetBoolSetting("display/window/energy_saving/keep_screen_on"))
            issues.Add("The handheld keep-screen-on option is disabled.");

        if (!GetBoolSetting("rendering/textures/vram_compression/import_etc2_astc"))
            issues.Add("ETC2/ASTC mobile texture import compression is not enabled.");

        foreach (string action in RequiredActions)
        {
            if (!InputMap.HasAction(action))
                issues.Add($"Required gameplay input action is missing: {action}.");
        }

        string mainScene = ProjectSettings.GetSetting(
            "application/run/main_scene", "").AsString();
        if (string.IsNullOrWhiteSpace(mainScene) ||
            !ResourceLoader.Exists(mainScene, "PackedScene"))
            issues.Add("The configured main scene is missing or is not a PackedScene.");

        return issues.ToArray();
    }

    public static bool ValidateAndReport()
    {
        string[] issues = GetIssues();
        if (issues.Length == 0)
        {
            GD.Print("[EOTR][PROJECT] Mobile renderer, Jolt, 60 Hz physics, input map, " +
                "texture compression and main scene all passed configuration validation.");
            return true;
        }

        foreach (string issue in issues)
            GD.PushError("[EOTR][PROJECT] " + issue);

        GD.PushError($"[EOTR][PROJECT] Mobile project configuration failed: {issues.Length} issue(s).");
        return false;
    }

    private static void CheckStringSetting(
        string path, string expected, ICollection<string> issues, string message)
    {
        string actual = ProjectSettings.GetSetting(path, "").AsString();
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            issues.Add($"{message} Setting '{path}' is '{actual}'.");
    }

    private static void CheckIntegerSetting(
        string path, int expected, ICollection<string> issues, string message)
    {
        int actual = ProjectSettings.GetSetting(path, -1).AsInt32();
        if (actual != expected)
            issues.Add($"{message} Setting '{path}' is {actual}.");
    }

    private static bool GetBoolSetting(string path) =>
        ProjectSettings.GetSetting(path, false).AsBool();
}
