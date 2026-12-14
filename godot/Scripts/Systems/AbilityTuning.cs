using Godot;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Shared, testable adaptations of the original Unity PlayerAbilityCaster rules.
/// Gameplay data remains in GameCatalog; this class only preserves combat math
/// and the Godot physics-safe dash adaptation.
/// </summary>
public static class AbilityTuning
{
    public const float DashInvulnerabilitySeconds = .18f;
    public const float GodotDashTravelSeconds = .18f;
    public const float ProjectileSpawnOffset = .7f;
    public const float DefaultProjectileLifetimeSeconds = 3f;
    public const float ForwardArcMinimumDot = -.1f;
    public const float GroundShockwaveHeightOffset = .25f;

    public static float CalculateDamageMultiplier(
        float transformationMultiplier, float progressionMultiplier) =>
        Math.Max(0, transformationMultiplier) * Math.Max(0, progressionMultiplier);

    public static bool PassesForwardArc(Vector3 fromPlayer, Vector3 forward)
    {
        if (fromPlayer.LengthSquared() <= .001f) return true;
        if (forward.LengthSquared() <= .001f) return true;
        return forward.Normalized().Dot(fromPlayer.Normalized()) >= ForwardArcMinimumDot;
    }
}
