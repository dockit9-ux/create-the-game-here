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
        self.assertIn("Assert.AreEqual(25, inventory.Currency)", source)
        self.assertIn("QuestSignalBus.Publish(\"quest.test.signal\", int.MaxValue)", source)


if __name__ == "__main__":
    unittest.main()
