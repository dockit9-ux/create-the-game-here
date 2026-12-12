import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class PlayerCombatHitWindowTests(unittest.TestCase):
    def test_melee_hit_windows_are_timed_and_pause_aware(self):
        source = read("Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs")
        self.assertIn("equippedWeapon.HeavyActiveSeconds", source)
        self.assertIn("equippedWeapon.LightActiveSeconds", source)
        self.assertNotIn("lightAttackActiveWindowSeconds", source)
        self.assertNotIn("heavyAttackActiveWindowSeconds", source)

        weapon = read("Assets/EchoesOfTheRift/Runtime/Combat/WeaponDefinition.cs")
        for contract in ("LightActiveSeconds", "HeavyActiveSeconds", "ConfigureAttackTiming",
                         "ClampFinite(lightActiveDuration", "ClampFinite(heavyActiveDuration"):
            self.assertIn(contract, weapon)

        window = source.split("private IEnumerator ApplyAttackWindow(", 1)[1].split(
            "private void ApplyAttackDamage(", 1
        )[0]
        self.assertIn("while (elapsed < duration)", window)
        self.assertIn("ApplyAttackDamage(heavy, step, damageScale,", window)
        self.assertIn("if (Time.timeScale > 0f)", window)
        self.assertIn("elapsed += Time.deltaTime", window)
        self.assertIn("yield return null", window)
        self.assertIn("if (ownHealth == null || !ownHealth.IsAlive)", window)

    def test_deduplication_scope_is_one_entire_swing_not_one_physics_query(self):
        source = read("Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs")
        window = source.split("private IEnumerator ApplyAttackWindow(", 1)[1].split(
            "private void ApplyAttackDamage(", 1
        )[0]
        damage = source.split("private void ApplyAttackDamage(", 1)[1].split(
            "private int GetAttackStyleParameter()", 1
        )[0]

        self.assertIn("hitTargets.Clear()", window)
        self.assertNotIn("hitTargets.Clear()", damage)
        self.assertIn("hitTargets.Contains(target)", damage)
        self.assertIn("hitTargets.Add(target)", damage)

    def test_overlap_capacity_is_bounded_and_saturation_is_reported_once(self):
        source = read("Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs")
        self.assertIn("private const int MaxAttackOverlapColliders = 64", source)
        self.assertIn("new Collider[MaxAttackOverlapColliders]", source)
        self.assertIn("count >= overlapBuffer.Length && !overlapBufferSaturationReported", source)
        self.assertIn("overlapBufferSaturationReported = true", source)
        self.assertIn("Debug.LogWarning(", source)

    def test_six_weapon_categories_have_distinct_authored_attack_timing_profiles(self):
        source = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        weapon_list = source.split("internal static WeaponDefinition[] EnsureAllWeapons()", 1)[1].split(
            "private static WeaponDefinition EnsureWeapon(", 1
        )[0]
        expected_profiles = {
            "Weapon_SingleSword.asset": ("0.12f", "0.28f", "0.13f", "0.19f", "0.34f", "0.62f"),
            "Weapon_DualBlades.asset": ("0.07f", "0.22f", "0.12f", "0.14f", "0.26f", "0.52f"),
            "Weapon_Greatsword.asset": ("0.20f", "0.36f", "0.20f", "0.28f", "0.48f", "0.84f"),
            "Weapon_Spear.asset": ("0.14f", "0.30f", "0.12f", "0.18f", "0.40f", "0.72f"),
            "Weapon_Bow.asset": ("0.24f", "0.40f", "0.08f", "0.12f", "0.46f", "0.78f"),
            "Weapon_Energy.asset": ("0.14f", "0.32f", "0.16f", "0.24f", "0.38f", "0.76f"),
        }
        for asset, timing_values in expected_profiles.items():
            self.assertIn(asset, weapon_list)
            for value in timing_values:
                self.assertIn(value, weapon_list)

        self.assertEqual(len(set(expected_profiles.values())), 6)

    def test_existing_generated_weapons_keep_combat_tuning_when_timing_profiles_refresh(self):
        source = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        ensure = source.split("private static WeaponDefinition EnsureWeapon(", 1)[1].split(
            "private static AbilityDefinition EnsureAbility(", 1
        )[0]
        self.assertIn("if (asset == null)", ensure)
        self.assertIn("asset.Configure(id, category, light, heavy, radius, reach, energy)", ensure)
        self.assertIn("asset.ConfigureAttackTiming(", ensure)
        self.assertNotIn("if (asset != null) return asset", ensure)
        self.assertLess(ensure.index("asset.ConfigureAttackTiming("), ensure.index("return asset"))

    def test_playmode_suite_covers_moving_targets_dedup_separate_swings_and_pause(self):
        source = read(
            "Assets/EchoesOfTheRift/Tests/PlayMode/PlayerCombatHitWindowPlayModeTests.cs"
        )
        for contract in (
            "ActiveWindow_DetectsTargetEnteringTheHitVolumeAfterWindup",
            "ActiveWindow_DeduplicatesMultipleCollidersForOneCharacter",
            "SeparateAttackWindows_CanHitTheSameCharacterAgain",
            "ActiveWindow_DoesNotDealDamageOrExpireWhilePaused",
            "Physics.SyncTransforms()",
            "Time.timeScale = 0f",
            "Time.timeScale = 1f",
        ):
            self.assertIn(contract, source)

        asmdef = read("Assets/EchoesOfTheRift/Tests/PlayMode/EchoesOfTheRift.PlayModeTests.asmdef")
        self.assertIn('"EchoesOfTheRift.Runtime"', asmdef)
        self.assertIn('"TestAssemblies"', asmdef)


if __name__ == "__main__":
    unittest.main()
