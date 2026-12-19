import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class GodotWeaponAnimationMappingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.generator = read("godot/art/source/generate_eotr_assets.py")
        cls.driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        cls.player = read("godot/Scripts/Actors/PlayerCharacter.cs")
        cls.combat = read("godot/Scripts/Systems/CombatController.cs")
        cls.runner = read("godot/Scripts/Tests/TestRunner.cs")

    def test_blender_authors_distinct_light_and_heavy_clips_for_all_six_weapon_categories(self):
        required = (
            "Attack_Sword_Light_1", "Attack_Sword_Light_2", "Attack_Sword_Light_3",
            "Attack_Sword_Heavy",
            "Attack_Dual_Light_1", "Attack_Dual_Light_2", "Attack_Dual_Light_3",
            "Attack_Dual_Heavy",
            "Attack_Greatsword_Light", "Attack_Greatsword_Heavy",
            "Attack_Spear_Light", "Attack_Spear_Heavy",
            "Attack_Bow_Light", "Attack_Bow_Heavy",
            "Attack_Energy_Light", "Attack_Energy_Heavy",
        )
        for clip in required:
            self.assertIn('add_action(rig, "' + clip + '"', self.generator)
        self.assertIn("for form_name, object_name, base_color, aura_color, metal_color, style in FORM_SPECS",
                      self.generator)

    def test_animation_driver_resolves_every_weapon_category_and_sword_combo_step(self):
        mappings = (
            '"single_sword" => heavy ? "Attack_Sword_Heavy" : $"Attack_Sword_Light_{step}"',
            '"dual_blades" => heavy ? "Attack_Dual_Heavy" : $"Attack_Dual_Light_{step}"',
            '"greatsword" => heavy ? "Attack_Greatsword_Heavy" : "Attack_Greatsword_Light"',
            '"spear" => heavy ? "Attack_Spear_Heavy" : "Attack_Spear_Light"',
            '"bow" => heavy ? "Attack_Bow_Heavy" : "Attack_Bow_Light"',
            '"energy_weapon" => heavy ? "Attack_Energy_Heavy" : "Attack_Energy_Light"',
        )
        self.assertIn("ResolveWeaponAttackClip(", self.driver)
        self.assertIn("PlayWeaponAttack(", self.driver)
        for mapping in mappings:
            self.assertIn(mapping, self.driver)
        self.assertIn("Mathf.Clamp(comboStep, 1, 3)", self.driver)

    def test_combat_controller_uses_equipped_weapon_style_and_combo_step_without_changing_damage_windows(self):
        self.assertIn("_owner.PlayCombatAction(weapon.Style, heavy, _comboStep)", self.combat)
        self.assertIn("ScanAttackTargets()", self.combat)
        self.assertIn("_phase = AttackPhase.Windup", self.combat)
        self.assertIn("_phase = AttackPhase.Active", self.combat)
        self.assertIn("_phase = AttackPhase.Recovery", self.combat)
        self.assertIn("_attackDamage = baseDamage * comboMultiplier * chargeMultiplier * contextMultiplier *",
                      self.combat)

    def test_player_routes_weapon_actions_to_the_preserved_animation_tree(self):
        self.assertIn("_animationDriver.PlayWeaponAttack(weaponStyle, heavy, comboStep)", self.player)
        self.assertIn("public void PlayCombatAction(bool heavy)", self.player)
        self.assertIn("public bool PlayAction(params string[] preferredClipNames)", self.driver)
        self.assertIn("SetUpperBodyBlend(1f)", self.driver)

    def test_runtime_acceptance_loads_all_weapon_clips_and_reaches_a_real_weapon_state(self):
        self.assertIn("requiredWeaponClips", self.runner)
        self.assertIn("weaponResolversMatch", self.runner)
        self.assertIn("clips.Length >= 39", self.runner)
        self.assertIn('PlayWeaponAttack("spear", heavy: false, comboStep: 2)', self.runner)
        self.assertIn('CurrentAnimationState == "Attack_Spear_Light"', self.runner)
        self.assertIn("weaponAnimationStarts && weaponStateReached", self.runner)


if __name__ == "__main__":
    unittest.main()
