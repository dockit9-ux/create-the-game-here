import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class WeaponSpecificCombatTests(unittest.TestCase):
    def setUp(self):
        self.source = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs"
        ).read_text(encoding="utf-8")

    def test_dual_blades_perform_two_separate_timed_light_strikes(self):
        source = self.source
        self.assertIn("category == WeaponCategory.DualBlades && !heavy", source)
        self.assertIn("ApplyAttackDamage(false, step, damageScale * dualBladeStrikeDamageMultiplier,", source)
        self.assertIn("-dualBladeLateralOffset, reachMultiplier, heightOffset)", source)
        self.assertIn("WaitForSeconds(dualBladeSecondStrikeDelay)", source)
        self.assertIn("damageScale * dualBladeStrikeDamageMultiplier,\n                        dualBladeLateralOffset, reachMultiplier, heightOffset)", source)
        self.assertIn("hitTargets.Clear()", source)

    def test_greatsword_uses_a_wider_frontal_cleave(self):
        source = self.source
        self.assertIn("wideGreatswordSweep = category == WeaponCategory.Greatsword", source)
        self.assertIn("radius *= greatswordSweepRadiusMultiplier", source)
        self.assertIn("wideGreatswordSweep ? -0.18f", source)

    def test_spear_uses_an_extended_narrow_capsule_thrust(self):
        source = self.source
        self.assertIn("spearThrust = category == WeaponCategory.Spear", source)
        self.assertIn("spearThrustReachBonus", source)
        self.assertIn("spearThrustRadiusMultiplier", source)
        self.assertIn("Physics.OverlapCapsuleNonAlloc", source)
        self.assertIn("spearThrust ? 0.28f", source)

    def test_energy_weapon_heavy_attack_is_an_omnidirectional_pulse(self):
        source = self.source
        self.assertIn("radialEnergyPulse = category == WeaponCategory.EnergyWeapon && heavy", source)
        self.assertIn("energyPulseRadiusMultiplier", source)
        self.assertIn("if (!radialEnergyPulse)", source)
        self.assertIn("center = radialEnergyPulse", source)
        self.assertIn("transform.position + Vector3.up * (energyPulseCenterHeight + heightOffset)", source)

    def test_bow_remains_a_ballistic_projectile_not_a_melee_hitbox(self):
        source = self.source
        bow = source.index("if (equippedWeapon.Category == WeaponCategory.Bow)")
        launch = source.index("LaunchBowProjectile(", bow)
        spear_or_sphere = source.index("Physics.OverlapCapsuleNonAlloc(", bow)
        self.assertLess(launch, spear_or_sphere)
        self.assertIn("bowProjectileGravity", source)
        self.assertIn("Physics.SphereCast", (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Abilities/RiftAbilityProjectile.cs"
        ).read_text(encoding="utf-8"))

    def test_attack_style_metadata_is_optional_and_category_specific(self):
        source = self.source
        self.assertIn('SetIntegerAnimationParameter("WeaponCategory"', source)
        self.assertIn('SetIntegerAnimationParameter("ComboStep"', source)
        self.assertIn('SetIntegerAnimationParameter("AttackStyle"', source)
        self.assertIn('SetIntegerAnimationParameter("AttackHeavy"', source)
        for value in ("DualBlades: return 1", "Greatsword: return 2", "Spear: return 3",
                      "Bow: return 4", "EnergyWeapon: return 5"):
            self.assertIn(value, source)

    def test_every_hit_query_remains_non_allocating_and_deduplicates_targets(self):
        source = self.source
        self.assertIn("Physics.OverlapSphereNonAlloc", source)
        self.assertIn("Physics.OverlapCapsuleNonAlloc", source)
        self.assertIn("hitTargets.Contains(target)", source)
        self.assertIn("hitTargets.Add(target)", source)


if __name__ == "__main__":
    unittest.main()
