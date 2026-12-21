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


if __name__ == "__main__":
    unittest.main()



def test_quest_definition_and_journal_preserve_unity_configuration_contract():
    catalog = read("godot/Scripts/Core/GameCatalog.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    unity = read("Assets/EchoesOfTheRift/Runtime/Quests/QuestDefinition.cs")
    quest_log = read("Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs")
    assert "requiredCount = Mathf.Max(1, count)" in unity
    assert "experienceReward = Mathf.Max(0, reward)" in unity
    assert "currencyReward = Mathf.Max(0, coins)" in unity
    assert "RequiredCount = Math.Max(1, objective.RequiredCount)" in catalog
    assert "Math.Max(0, experienceReward)" in catalog
    assert "Math.Max(0, currencyReward)" in catalog
    assert "unity_quest_definition_preserves_valid_bilingual_multi_objectives_and_normalizes_required_counts" in runner
    assert "unity_quest_log_journal_renders_arabic_and_english_titles_descriptions_and_objectives" in runner
    assert "GetJournalLines()" in quest_log
    assert "DisplayTitle" in quest_log and "DisplayDescription" in quest_log
    assert "ProgressChanged" in quest_log


def test_godot_quest_journal_includes_the_unity_description_and_progress_lines():
    service = read("godot/Scripts/Systems/QuestService.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    unity = read("Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs")
    assert 'lines.Add(english ? definition.DescriptionEn : definition.DescriptionAr);' in service
    assert 'lines.Add($"  • {description} ({value}/{objective.RequiredCount})");' in service
    assert 'lines.Add(string.Empty);' in service
    assert 'lines.Add(definition.DisplayDescription);' in unity
    assert 'unity_quest_log_journal_renders_arabic_and_english_titles_descriptions_and_objectives' in runner
