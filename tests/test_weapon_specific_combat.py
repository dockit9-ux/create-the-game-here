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
        self.assertIn("yield return ApplyAttackWindow(false, step,", source)
        self.assertIn("damageScale * dualBladeStrikeDamageMultiplier,\n                    -dualBladeLateralOffset, reachMultiplier, heightOffset, strikeWindow", source)
        self.assertIn("WaitForSeconds(dualBladeSecondStrikeDelay)", source)
        self.assertIn("dualBladeLateralOffset, reachMultiplier, heightOffset, strikeWindow", source)
        self.assertIn("hitTargets.Clear()", source)
        self.assertIn("float strikeWindow = activeWindow * 0.5f", source)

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

    def test_melee_hit_windows_sample_non_alloc_queries_and_deduplicate_per_swing(self):
        source = self.source
        window_start = source.index("private IEnumerator ApplyAttackWindow(")
        damage_start = source.index("private void ApplyAttackDamage(", window_start)
        window = source[window_start:damage_start]
        damage_end = source.index("private int GetAttackStyleParameter()", damage_start)
        damage = source[damage_start:damage_end]

        self.assertIn("hitTargets.Clear()", window)
        self.assertIn("while (elapsed < duration)", window)
        self.assertIn("ApplyAttackDamage(heavy, step, damageScale,", window)
        self.assertIn("yield return null", window)
        self.assertIn("if (Time.timeScale > 0f)", window)
        self.assertIn("elapsed += Time.deltaTime", window)
        self.assertNotIn("hitTargets.Clear()", damage)
        self.assertIn("Physics.OverlapSphereNonAlloc", damage)
        self.assertIn("Physics.OverlapCapsuleNonAlloc", damage)
        self.assertIn("hitTargets.Contains(target)", damage)
        self.assertIn("hitTargets.Add(target)", damage)

    def test_bow_emits_one_projectile_instead_of_repeating_inside_melee_window(self):
        attack = self.source.split("private IEnumerator AttackSequence(", 1)[1].split("private IEnumerator ApplyAttackWindow(", 1)[0]
        marker = "else if (category == WeaponCategory.Bow)"
        self.assertIn(marker, attack)
        branch_start = attack.index(marker)
        opening = attack.index("{", branch_start)
        depth = 0
        branch_end = -1
        for index in range(opening, len(attack)):
            if attack[index] == "{":
                depth += 1
            elif attack[index] == "}":
                depth -= 1
                if depth == 0:
                    branch_end = index
                    break
        self.assertGreaterEqual(branch_end, 0, "Bow branch braces must be balanced.")
        bow_branch = attack[opening + 1:branch_end]
        self.assertIn("ApplyAttackDamage(heavy, step, damageScale, 0f, reachMultiplier, heightOffset)", bow_branch)
        self.assertEqual(bow_branch.count("ApplyAttackDamage("), 1)
        self.assertNotIn("ApplyAttackWindow(", bow_branch)

    def test_every_weapon_category_reads_its_own_authored_timing_data(self):
        controller = self.source
        definition = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Combat/WeaponDefinition.cs"
        ).read_text(encoding="utf-8")
        bootstrap = (
            ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs"
        ).read_text(encoding="utf-8")

        self.assertIn("equippedWeapon.HeavyActiveSeconds", controller)
        self.assertIn("equippedWeapon.LightActiveSeconds", controller)
        for member in (
            "LightWindup", "HeavyWindup", "LightActiveSeconds", "HeavyActiveSeconds",
            "LightRecovery", "HeavyRecovery", "ConfigureAttackTiming",
        ):
            self.assertIn(member, definition)
        for category in (
            "Weapon_SingleSword.asset", "Weapon_DualBlades.asset",
            "Weapon_Greatsword.asset", "Weapon_Spear.asset",
            "Weapon_Bow.asset", "Weapon_Energy.asset",
        ):
            self.assertIn(category, bootstrap)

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
