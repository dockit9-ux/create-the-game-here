import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionalQuestTests(unittest.TestCase):
    def test_four_later_regions_have_unique_bilingual_quest_givers(self):
        source = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        for npc_id, quest_id in (
            ("npc.ember.marek", "quest.ember.ashen_forge"),
            ("npc.frost.eira", "quest.frost.blueglass_cavern"),
            ("npc.mire.salim", "quest.mire.drowned_chapel"),
            ("npc.citadel.veyra", "quest.citadel.void_vault"),
        ):
            self.assertIn(npc_id, source)
            self.assertIn(quest_id, source)
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("CreateRegionalQuestGivers(region, storyNpcs)", builder)
        for npc_id in ("npc.ember.marek", "npc.frost.eira",
                       "npc.mire.salim", "npc.citadel.veyra"):
            self.assertIn(npc_id, builder)

    def test_regional_quests_require_both_region_resource_and_location_signals(self):
        source = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        pairs = (
            ("world.resource_gathered.region.ember.item.ember_core", "world.location_discovered.loc.ember.ashen_forge"),
            ("world.resource_gathered.region.frost.item.frost_essence", "world.location_discovered.loc.frost.blueglass_cavern"),
            ("world.resource_gathered.region.mire.item.rift_shard", "world.location_discovered.loc.mire.drowned_chapel"),
            ("world.resource_gathered.region.citadel.item.rift_shard", "world.location_discovered.loc.citadel.void_vault"),
        )
        for resource_signal, location_signal in pairs:
            self.assertIn(resource_signal, source)
            self.assertIn(location_signal, source)

    def test_resource_nodes_publish_optional_region_objective_signal(self):
        resource = read("Assets/EchoesOfTheRift/Runtime/World/ResourceNodeInteractable.cs")
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("additionalQuestSignalId", resource)
        self.assertIn("QuestSignalBus.Publish(additionalQuestSignalId, quantity)", resource)
        self.assertIn("objectiveSignalId: objectiveSignal", builder)

    def test_campaign_ending_journal_requires_five_valid_completed_choices(self):
        journal = read("godot/Scripts/Systems/CampaignChapterJournal.cs")
        self.assertIn("bool allDecisions = quests.HasAllCompletedCampaignDecisions;", journal)
        self.assertNotIn("quests.StoryChoices.Count == NarrativeChoiceCatalog.Choices.Count", journal)
        quest_service = read("godot/Scripts/Systems/QuestService.cs")
        self.assertIn("NarrativeChoiceCatalog.Choices.All(HasResolvedCampaignChoice)", quest_service)
        self.assertIn("NarrativeChoiceCatalog.TryResolveOption(", quest_service)
        self.assertIn("option is not null", quest_service)

    def test_active_quests_are_not_offered_again_by_npc_dialogue(self):
        quest_log = read("Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs")
        dialogue = read("Assets/EchoesOfTheRift/Runtime/NPCs/DialogueSession.cs")
        self.assertIn("public bool IsActive(string questId)", quest_log)
        self.assertIn("!questLog.IsActive(currentNpc.QuestIdToOffer)", dialogue)


if __name__ == "__main__":
    unittest.main()
