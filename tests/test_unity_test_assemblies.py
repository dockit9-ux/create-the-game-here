import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TEST_ROOT = ROOT / "Assets/EchoesOfTheRift/Tests"


class UnityTestAssemblyMetadataTests(unittest.TestCase):
    def load_asmdef(self, relative_path):
        path = TEST_ROOT / relative_path
        self.assertTrue(path.is_file(), f"Missing Unity test assembly: {path}")
        return json.loads(path.read_text(encoding="utf-8"))

    def test_edit_mode_test_assembly_references_runtime_and_editor(self):
        assembly = self.load_asmdef("EditMode/EchoesOfTheRift.EditModeTests.asmdef")
        self.assertEqual(assembly["name"], "EchoesOfTheRift.EditModeTests")
        self.assertEqual(assembly["references"], ["EchoesOfTheRift.Runtime"])
        self.assertEqual(assembly["includePlatforms"], ["Editor"])
        self.assertIn("TestAssemblies", assembly["optionalUnityReferences"])
        self.assertFalse(assembly["autoReferenced"])

    def test_play_mode_test_assembly_references_runtime_and_test_framework(self):
        assembly = self.load_asmdef("PlayMode/EchoesOfTheRift.PlayModeTests.asmdef")
        self.assertEqual(assembly["name"], "EchoesOfTheRift.PlayModeTests")
        self.assertEqual(assembly["references"], ["EchoesOfTheRift.Runtime"])
        self.assertIn("TestAssemblies", assembly["optionalUnityReferences"])
        self.assertFalse(assembly["autoReferenced"])

    def test_edit_mode_tests_cover_core_data_contracts_and_save_slot_guards(self):
        source = (
            TEST_ROOT / "EditMode/CoreDataContractTests.cs"
        ).read_text(encoding="utf-8")
        for contract in (
            "DamageInfo_ClampsNegativeDamageAndNormalizesDirection",
            "DamageInfo_UsesZeroDirectionForDegenerateVector",
            "WeaponDefinition_ClampsInvalidConfigurationValues",
            "QuestDefinition_HandlesNullObjectivesAndNegativeRewards",
            "GameSaveData_UsesCurrentSchemaAndSafeCollectionDefaults",
            "SaveService_RejectsInvalidSlotNumbersWithoutTouchingSaveFiles",
        ):
            self.assertIn(contract, source)

    def test_edit_mode_suite_covers_transformation_unlock_save_integrity(self):
        source = (
            TEST_ROOT / "EditMode/TransformationUnlockSaveTests.cs"
        ).read_text(encoding="utf-8")
        for contract in (
            "RestoreAndCapture_UseFormIdentityNotCatalogueArrayOrder",
            "RestoreCaptureAndUnlock_InvalidEnumValuesAreIgnoredSafely",
            "Restore_AlwaysKeepsTheIntroductoryFormUnlocked",
            "controller.Restore(saved)",
            "controller.Capture(captured)",
        ):
            self.assertIn(contract, source)

    def test_edit_mode_suite_covers_boss_gated_transformation_unlocks(self):
        source = (
            TEST_ROOT / "EditMode/TransformationUnlockSaveTests.cs"
        ).read_text(encoding="utf-8")
        for contract in (
            "BossVictory_UnlocksOnlyTheTransformationConfiguredForThatMilestone",
            "Restore_ReconcilesBossMilestonesWithTransformationUnlocks",
            "bossProgression.MarkBossDefeated",
            "bossProgression.Restore",
        ):
            self.assertIn(contract, source)

    def test_play_mode_suite_covers_real_transformation_model_switching(self):
        source = (
            TEST_ROOT / "PlayMode/TransformationVisualSetPlayModeTests.cs"
        ).read_text(encoding="utf-8")
        for contract in (
            "Configure_UsesTheBaseHeroAndKeepsAllTransformationModelsHidden",
            "ActivateForm_ShowsOnlyTheSelectedRigAndReturnsItsRenderers",
            "SwitchingForms_HidesThePreviousRigWithoutDuplicatingVisibleCharacters",
            "RestoreBaseVisual_HidesEveryFormAndRestoresTheOriginalHero",
            "ActivateMissingForm_DoesNotHideTheCurrentCharacter",
        ):
            self.assertIn(contract, source)

    def test_play_mode_tests_cover_pool_reuse_and_stale_delayed_leases(self):
        source = (
            TEST_ROOT / "PlayMode/RuntimeObjectPoolPlayModeTests.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("SpawnReleaseAndSpawn_ReusesTheSamePooledInstance", source)
        self.assertIn("DelayedRelease_FromAnOldLeaseDoesNotReleaseAReusedInstance", source)
        self.assertIn("RuntimeObjectPool.ReleaseAfter(first, 0f)", source)


if __name__ == "__main__":
    unittest.main()
