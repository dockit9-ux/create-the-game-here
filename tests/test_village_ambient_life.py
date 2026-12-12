import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class VillageAmbientLifeTests(unittest.TestCase):
    def test_each_region_has_its_own_bilingual_non_quest_resident(self):
        catalogue = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        residents = (
            "npc.verdant.alen", "npc.ember.baran", "npc.frost.helia",
            "npc.mire.sada", "npc.citadel.orin",
        )
        for resident_id in residents:
            self.assertIn(resident_id, catalogue)
            start = catalogue.index('"' + resident_id + '"')
            end = catalogue.index('),', start)
            definition = catalogue[start:end]
            self.assertIn("LocalizedLine", definition)
            self.assertIn('}, ""', definition)

    def test_each_village_spawns_its_resident_with_a_cyclic_route(self):
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("CreateVillageResident(location, center, storyNpcs)", builder)
        for resident_id in (
            "npc.verdant.alen", "npc.ember.baran", "npc.frost.helia",
            "npc.mire.sada", "npc.citadel.orin",
        ):
            self.assertIn(resident_id, builder)
        self.assertIn("AmbientVillagerWanderBehaviour", builder)
        self.assertIn("wanderer.Configure(new[]", builder)
        self.assertIn("Vector3 residentGroundPosition", builder)
        self.assertIn("Vector3 residentPosition = villager.transform.position", builder)
        self.assertIn("position.y += 0.95f", builder)

    def test_ambient_wanderer_copies_route_and_cycles_with_pauses(self):
        source = read("Assets/EchoesOfTheRift/Runtime/NPCs/AmbientVillagerWanderBehaviour.cs")
        self.assertIn("public void Configure(Vector3[] route", source)
        self.assertIn("waypoints = new Vector3[route.Length]", source)
        self.assertIn("(waypointIndex + 1) % waypoints.Length", source)
        self.assertIn("pauseAtWaypointSeconds", source)
        self.assertIn("Time.deltaTime", source)

    def test_story_quest_givers_remain_separate_from_residents(self):
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("CreateRegionalQuestGivers(region, storyNpcs)", builder)
        self.assertIn("CreateVillageResident(location, center, storyNpcs)", builder)
        source = read("Assets/EchoesOfTheRift/Runtime/NPCs/DialogueSession.cs")
        self.assertIn("!string.IsNullOrWhiteSpace(currentNpc.QuestIdToOffer)", source)


if __name__ == "__main__":
    unittest.main()
