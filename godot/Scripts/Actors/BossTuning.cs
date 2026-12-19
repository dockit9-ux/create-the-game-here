using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Actors;

/// <summary>Source-matched regional boss combat phase coefficients and projectile geometry.</summary>
public static class BossTuning
{
    public const float PhaseOneDamageMultiplier = 1f;
    public const float PhaseTwoDamageMultiplier = 1.22f;
    public const float PhaseThreeDamageMultiplier = 1.55f;
    public const float PhaseOneCooldownMultiplier = 1f;
    public const float PhaseTwoCooldownMultiplier = .86f;
    public const float PhaseThreeCooldownMultiplier = .72f;
    public const float PhaseMovementMultiplier = 1.08f;

    public const float ProjectileLifetimeSeconds = 7f;
    public const float ProjectileCollisionRadius = .22f;
    public const float ProjectileSpawnForwardOffset = 1.35f;
    public const float ProjectileOriginHeight = 1.65f;
    public const float ProjectileTelegraphHeight = .35f;
    public const float TelegraphSurfaceOffset = .04f;

    public static float DamageMultiplier(int phaseIndex) => phaseIndex switch
    {
        2 => PhaseThreeDamageMultiplier,
        1 => PhaseTwoDamageMultiplier,
        _ => PhaseOneDamageMultiplier
    };

    public static float CooldownMultiplier(int phaseIndex) => phaseIndex switch
    {
        2 => PhaseThreeCooldownMultiplier,
        1 => PhaseTwoCooldownMultiplier,
        _ => PhaseOneCooldownMultiplier
    };

    public static float TelegraphMultiplier(int phaseIndex) => phaseIndex switch
    {
        2 => .86f,
        1 => .94f,
        _ => 1f
    };

    public static float RecoveryMultiplier(int phaseIndex) => phaseIndex switch
    {
        2 => .84f,
        1 => .92f,
        _ => 1f
    };

    /// <summary>Moves boss patterns toward stronger area denial and rift attacks as phases escalate.</summary>
    public static float AttackPatternWeight(int phaseIndex, BossAttackStyle style) =>
        (Math.Clamp(phaseIndex, 0, 2), style) switch
        {
            (0, BossAttackStyle.MeleeSweep) => 1.35f,
            (0, BossAttackStyle.GroundShockwave) => 1f,
            (0, BossAttackStyle.RiftProjectile) => .72f,
            (1, BossAttackStyle.MeleeSweep) => 1.05f,
            (1, BossAttackStyle.GroundShockwave) => 1.3f,
            (1, BossAttackStyle.RiftProjectile) => 1.12f,
            (2, BossAttackStyle.MeleeSweep) => 1f,
            (2, BossAttackStyle.GroundShockwave) => 1.32f,
            (2, BossAttackStyle.RiftProjectile) => 1.52f,
            _ => 1f
        };

    public static int ResolvePhaseIndex(
        float healthFraction, float secondPhaseThreshold, float finalPhaseThreshold)
    {
        if (!float.IsFinite(healthFraction))
            return 0;

        float safeHealth = Math.Clamp(healthFraction, 0f, 1f);
        float safeSecond = Math.Clamp(
            float.IsFinite(secondPhaseThreshold) ? secondPhaseThreshold : .68f, 0f, 1f);
        float safeFinal = Math.Clamp(
            float.IsFinite(finalPhaseThreshold) ? finalPhaseThreshold : .32f, 0f, safeSecond);
        return safeHealth <= safeFinal ? 2 :
            safeHealth <= safeSecond ? 1 : 0;
    }
}