import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class ResourceNumericSafetySourceTests(unittest.TestCase):
    def read(self, relative_path):
        return (ROOT / relative_path).read_text(encoding="utf-8")

    def test_damage_info_sanitizes_non_finite_values(self):
        source = self.read("Assets/EchoesOfTheRift/Runtime/Combat/DamageInfo.cs")
        self.assertIn("IsFinite(amount)", source)
        self.assertIn("IsFinite(point)", source)
        self.assertIn("IsFinite(direction)", source)
        self.assertIn("float.IsNaN", source)
        self.assertIn("float.IsInfinity", source)

    def test_health_mutators_reject_non_finite_inputs(self):
        source = self.read("Assets/EchoesOfTheRift/Runtime/Combat/CombatHealth.cs")
        for contract in (
            "if (!IsFinite(amount) || amount <= 0f) return;",
            "if (!IsFinite(value)) return;",
            "if (!IsFinite(bonus)) return;",
            "if (!IsFinite(multiplier)) return;",
            "if (!IsFinite(seconds) || seconds <= 0f) return;",
        ):
            self.assertIn(contract, source)

    def test_energy_and_stamina_reject_non_finite_values(self):
        for path in (
            "Assets/EchoesOfTheRift/Runtime/Combat/EnergyResource.cs",
            "Assets/EchoesOfTheRift/Runtime/Combat/StaminaResource.cs",
        ):
            source = self.read(path)
            self.assertIn("float.IsNaN", source)
            self.assertIn("float.IsInfinity", source)
            self.assertIn("!IsFinite(amount)", source)
            self.assertIn("!IsFinite(value)", source)

    def test_unity_edit_mode_regressions_cover_resource_corruption_paths(self):
        source = self.read("Assets/EchoesOfTheRift/Tests/EditMode/ResourceNumericSafetyTests.cs")
        for contract in (
            "DamageInfo_SanitizesNonFiniteAmountsAndVectors",
            "EnergyResource_RejectsNonFiniteMutationsWithoutCorruptingState",
            "StaminaResource_RejectsNonFiniteMutationsWithoutCorruptingState",
            "CombatHealth_RejectsNonFiniteMutationsWithoutCorruptingState",
        ):
            self.assertIn(contract, source)


if __name__ == "__main__":
    unittest.main()
