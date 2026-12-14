namespace EchoesOfTheRift.Systems;

/// <summary>
/// Centralized combat timing, hit geometry and weapon combo values ported from
/// the preserved Unity combat controllers. Keeping these values explicit makes
/// balance parity testable and prevents per-weapon behavior from collapsing
/// into one generic attack.
/// </summary>
public static class CombatTuning
{
    public const float BlockStaminaPerSecond = 7f;
    public const float PerfectParryWindowSeconds = .22f;
    public const float DodgeStaminaCost = 24f;
    public const float DodgeDurationSeconds = .2f;
    public const float DodgeCooldownSeconds = .7f;
    public const float DodgeSpeed = 8f;
    public const float StaminaRegenerationPerSecond = 24f;
    public const float StaminaRegenerationDelaySeconds = .85f;

    public const float HeavyAttackStaminaCost = 18f;
    public const float ChargedHeavyAdditionalStaminaCost = 8f;
    public const float MinimumHeavyChargeSeconds = .22f;
    public const float MaximumHeavyChargeSeconds = 1.15f;
    public const float MaximumHeavyChargeDamageMultiplier = 1.8f;
    public const float HeavyAttackDamageMultiplier = 1.35f;
    public const float ComboResetSeconds = 1.1f;
    public const float ComboBufferSeconds = .95f;

    public const float DualBladeSecondStrikeDelaySeconds = .12f;
    public const float DualBladeStrikeDamageMultiplier = .52f;
    public const float DualBladeLateralOffset = .18f;
    public const float GreatswordSweepRadiusMultiplier = 1.45f;
    public const float SpearThrustReachBonus = 1.35f;
    public const float SpearThrustRadiusMultiplier = .58f;
    public const float EnergyPulseRadiusMultiplier = 1.65f;

    public const float SprintAttackDamageMultiplier = 1.16f;
    public const float AirborneAttackDamageMultiplier = 1.12f;
    public const float SprintAttackReachMultiplier = 1.2f;
    public const float AerialAttackHeightOffset = .38f;

    public const float BowProjectileSpeed = 34f;
    public const float BowProjectileLifetimeSeconds = 3.2f;
    public const float BowProjectileCollisionRadius = .09f;
    public const float BowProjectileKnockback = 1.2f;
    public const float BowProjectileGravity = 9.81f;
    public const float BowProjectileMuzzleOffset = .65f;
    public const float BowAimHeightOffset = .65f;

    public const float PerfectParryEnemyStaggerSeconds = .9f;
    public const float PerfectParryBossStaggerSeconds = .65f;

    public static int GetMaximumComboSteps(string weaponStyle) => weaponStyle switch
    {
        "dual_blades" => 4,
        "greatsword" => 2,
        "bow" => 1,
        _ => 3
    };

    public static float GetLightComboMultiplier(string weaponStyle, int step) =>
        weaponStyle switch
        {
            "dual_blades" => step switch { 1 => .86f, 2 => .94f, 3 => 1.05f, _ => 1.18f },
            "greatsword" => step == 1 ? 1.05f : 1.45f,
            "spear" => .95f + (step - 1) * .16f,
            "energy_weapon" => 1f + (step - 1) * .18f,
            _ => 1f + (step - 1) * .12f
        };
}
