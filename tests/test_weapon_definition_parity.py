import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class WeaponDefinitionParityTests(unittest.TestCase):
    def test_godot_factory_preserves_unity_weapon_timing_defaults_and_bounds(self):
        unity = read("Assets/EchoesOfTheRift/Runtime/Combat/WeaponDefinition.cs")
        godot = read("godot/Scripts/Core/GameCatalog.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("public void ConfigureAttackTiming(", unity)
        for expected in (
            "lightWindup = ClampFinite(lightWindupSeconds, 0.12f, 0f, 2f)",
            "heavyWindup = ClampFinite(heavyWindupSeconds, 0.28f, 0f, 2f)",
            "lightActiveSeconds = ClampFinite(lightActiveDuration, 0.13f, 0.02f, 0.75f)",
            "heavyActiveSeconds = ClampFinite(heavyActiveDuration, 0.18f, 0.02f, 0.75f)",
            "lightRecovery = ClampFinite(lightRecoverySeconds, 0.34f, 0f, 5f)",
            "heavyRecovery = ClampFinite(heavyRecoverySeconds, 0.62f, 0f, 5f)",
        ):
            self.assertIn(expected, unity)
        for expected in (
            "float lightWindupSeconds = .12f",
            "float heavyWindupSeconds = .28f",
            "float lightActiveDuration = .13f",
            "float heavyActiveDuration = .18f",
            "float lightRecoverySeconds = .34f",
            "float heavyRecoverySeconds = .62f",
            "ClampFinite(lightWindupSeconds, .12f, 0f, 2f)",
            "ClampFinite(heavyWindupSeconds, .28f, 0f, 2f)",
            "ClampFinite(lightActiveDuration, .13f, .02f, .75f)",
            "ClampFinite(heavyActiveDuration, .18f, .02f, .75f)",
            "ClampFinite(lightRecoverySeconds, .34f, 0f, 5f)",
            "ClampFinite(heavyRecoverySeconds, .62f, 0f, 5f)",
        ):
            self.assertIn(expected, godot)
        self.assertIn("unity_weapon_definition_invalid_configuration_is_clamped_in_godot_data_factory", runner)
        self.assertIn("unity_weapon_definition_uses_original_default_attack_timing_values", runner)


if __name__ == "__main__":
    unittest.main()
