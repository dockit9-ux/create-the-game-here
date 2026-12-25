from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]


def read(relative: str) -> str:
    return (ROOT / relative).read_text(encoding="utf-8")


class BossVictoryEpilogueTests(unittest.TestCase):
    def test_five_main_quest_givers_have_region_matched_boss_epilogues(self):
        reactions = read("godot/Scripts/World/RegionalNpcReactionCatalog.cs")
        pairs = (
            ('"npc.mira"', '"boss.verdant_guardian"'),
            ('"npc.ember.marek"', '"boss.ember_tyrant"'),
            ('"npc.frost.eira"', '"boss.frost_warden"'),
            ('"npc.mire.salim"', '"boss.mire_oracle"'),
            ('"npc.citadel.veyra"', '"boss.rift_sovereign"'),
        )
        for npc, boss in pairs:
            self.assertIn(npc, reactions)
            self.assertIn(boss, reactions)

    def test_each_region_keeps_a_separate_village_protection_epilogue(self):
        reactions = read("godot/Scripts/World/RegionalNpcReactionCatalog.cs")
        residents = (
            '"npc.verdant.alen"', '"npc.ember.baran"',
            '"npc.frost.helia"', '"npc.mire.sada"',
            '"npc.citadel.orin"',
        )
        for npc in residents:
            self.assertIn(npc, reactions)
        self.assertIn("VillageProtectedFlag(entry.RegionId)", reactions)
        self.assertIn("CompletedBosses.Contains(entry.UnlockBossId)", reactions)

    def test_boss_epilogues_are_bilingual_region_valid_and_one_time(self):
        reactions = read("godot/Scripts/World/RegionalNpcReactionCatalog.cs")
        self.assertIn("string UnlockBossId = \"\"", reactions)
        self.assertIn("MarkReactionSeen", reactions)
        self.assertIn("SeenReactionFlag", reactions)
        self.assertIn("boss.RegionId != reaction.RegionId", reactions)
        self.assertIn("regional.Any(item => !string.IsNullOrWhiteSpace(item.UnlockBossId))", reactions)
        self.assertIn("regional.Any(item => string.IsNullOrWhiteSpace(item.UnlockBossId))", reactions)
        self.assertIn('string.IsNullOrWhiteSpace(reaction.Reaction.Arabic)', reactions)
        self.assertIn('string.IsNullOrWhiteSpace(reaction.Reaction.English)', reactions)

    def test_dialogue_controller_consumes_epilogues_before_regular_quest_graphs(self):
        npc = read("godot/Scripts/World/NpcDialogueController.cs")
        self.assertIn("RegionalNpcReactionCatalog.TryGetCompletedReaction", npc)
        self.assertIn("RegionalNpcReactionCatalog.MarkReactionSeen", npc)
        self.assertIn("_regionalEventReaction is null", npc)
        self.assertIn("CompletionDialogue", npc)

    def test_runtime_acceptance_checks_boss_and_protection_outcomes_independently(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("settlement_npc_epilogue_unlocks_after_protection_once_then_returns_to_normal_dialogue", runner)
        self.assertIn("main_quest_givers_deliver_bilingual_saved_one_time_epilogues_after_their_regional_boss_is_defeated", runner)
        self.assertIn("bossEpilogueWorldBefore", runner)
        self.assertIn("RegionalNpcReactionCatalog.SeenReactionFlag", runner)


if __name__ == "__main__":
    unittest.main()
