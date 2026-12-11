import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class QuestCompletionDialogueTests(unittest.TestCase):
    def test_npc_definition_serializes_separate_completion_lines(self):
        source = read("Assets/EchoesOfTheRift/Runtime/NPCs/NPCDefinition.cs")
        self.assertIn("completedQuestDialogueLines", source)
        self.assertIn("CompletedQuestDialogueLines", source)
        self.assertIn("completedQuestDialogueLines = completedLines", source)

    def test_all_eight_quest_givers_have_custom_bilingual_completion_lines(self):
        source = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        self.assertIn("BuildQuestCompletionDialogue(id)", source)
        for npc_id in (
            "npc.mira", "npc.rami", "npc.sahar", "npc.nabil",
            "npc.ember.marek", "npc.frost.eira",
            "npc.mire.salim", "npc.citadel.veyra",
        ):
            self.assertIn('case "' + npc_id + '":', source)
        self.assertIn("english = ", source)
        self.assertIn("arabic = ", source)

    def test_dialogue_session_selects_completion_lines_only_for_completed_quests(self):
        source = read("Assets/EchoesOfTheRift/Runtime/NPCs/DialogueSession.cs")
        self.assertIn("activeQuestLog.IsCompleted(npc.QuestIdToOffer)", source)
        self.assertIn("usingCompletedQuestDialogue", source)
        self.assertIn("currentNpc.CompletedQuestDialogueLines", source)
        self.assertIn("LocalizedLine[] lines = ActiveDialogueLines", source)

    def test_completed_or_active_quests_are_never_offered_again(self):
        source = read("Assets/EchoesOfTheRift/Runtime/NPCs/DialogueSession.cs")
        self.assertIn("!questLog.IsCompleted(currentNpc.QuestIdToOffer)", source)
        self.assertIn("!questLog.IsActive(currentNpc.QuestIdToOffer)", source)
        self.assertIn("usingCompletedQuestDialogue = false", source)


if __name__ == "__main__":
    unittest.main()
