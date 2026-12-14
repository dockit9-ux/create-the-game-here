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
}