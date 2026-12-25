import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class QuestSaveIntegritySourceTests(unittest.TestCase):
    def test_restore_rejects_duplicate_and_invalid_active_quest_records(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs").read_text(encoding="utf-8")
        self.assertIn("string.IsNullOrWhiteSpace(saved.questId)", source)
        self.assertIn("FindActiveState(saved.questId) != null", source)

    def test_objective_progress_uses_wide_intermediate_to_prevent_integer_overflow(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs").read_text(encoding="utf-8")
        self.assertIn("long accumulatedProgress = (long)previous + amount", source)
        self.assertIn("Math.Min((long)objective.RequiredCount, accumulatedProgress)", source)

    def test_edit_mode_regression_covers_duplicate_rewards_and_large_signal(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Tests/EditMode/QuestSaveIntegrityTests.cs").read_text(encoding="utf-8")
        self.assertIn("Restore_DeduplicatesActiveQuestRecordsAndSaturatesLargeProgressSignals", source)
        self.assertIn("Assert.AreEqual(25, inventory.Currency,", source)
        self.assertIn("QuestSignalBus.Publish(\"quest.test.signal\", int.MaxValue)", source)

    def test_quest_definition_and_journal_preserve_unity_configuration_contract(self):
        catalog = (ROOT / "godot/Scripts/Core/GameCatalog.cs").read_text(encoding="utf-8")
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        unity = (ROOT / "Assets/EchoesOfTheRift/Runtime/Quests/QuestDefinition.cs").read_text(encoding="utf-8")
        service = (ROOT / "godot/Scripts/Systems/QuestService.cs").read_text(encoding="utf-8")
        self.assertIn("requiredCount = Mathf.Max(1, count)", unity)
        self.assertIn("experienceReward = Mathf.Max(0, reward)", unity)
        self.assertIn("currencyReward = Mathf.Max(0, coins)", unity)
        self.assertIn("RequiredCount = Math.Max(1, objective.RequiredCount)", catalog)
        self.assertIn("Math.Max(0, experienceReward)", catalog)
        self.assertIn("Math.Max(0, currencyReward)", catalog)
        self.assertIn("unity_quest_definition_preserves_valid_bilingual_multi_objectives_and_normalizes_required_counts", runner)
        self.assertIn("unity_quest_log_journal_renders_arabic_and_english_titles_descriptions_and_objectives", runner)
        self.assertIn("lines.Add(english ? definition.DescriptionEn : definition.DescriptionAr);", service)
        self.assertIn('lines.Add("✓ " +', service)
        self.assertIn("No quests yet. Speak to the people of the world to accept quests.", service)



    def test_godot_quest_journal_lists_completed_entries_and_bilingual_empty_state(self):
        service = (ROOT / "godot/Scripts/Systems/QuestService.cs").read_text(encoding="utf-8")
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        self.assertIn('lines.Add("✓ " +', service)
        self.assertIn('"Completed"', service)
        self.assertIn('"مكتملة"', service)
        self.assertIn("No quests yet. Speak to the people of the world to accept quests.", service)
        self.assertIn("TestEmptyQuestJournalState()", runner)
        self.assertIn("unity_quest_log_journal_lists_completed_quests_in_arabic_and_english", runner)
        self.assertIn("unity_quest_log_displays_bilingual_empty_state_without_active_or_completed_quests", runner)
