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


    def test_regional_merchants_live_inside_their_new_furnished_shop_or_workshop_interiors(self):
        population = read("godot/Scripts/World/RegionPopulationCatalog.cs")
        for expected in (
            'new("merchant.verdant.lina", "herbalist", "لينا العشّابة", "Lina, Herbalist", new(0f, .45f, 14f))',
            'new("merchant.ember.tarek", "blacksmith", "طارق حدّاد الرماد", "Tarek, Ashfall Blacksmith", new(12f, .55f, 9f))',
            'new("merchant.frost.edda", "trader", "إدّا تاجرة الصقيع", "Edda, Frostholm Trader", new(0f, .45f, 14f))',
            'new("merchant.mire.nour", "herbalist", "نور عشّابة المستنقع", "Nour, Mire Herbalist", new(24f, .3f, -4f))',
            'new("merchant.citadel.khal", "blacksmith", "خال حدّاد الحراسة", "Khal, Last Vigil Blacksmith", new(-13f, .6f, 2f))',
        ):
            self.assertIn(expected, population)
        settlements = read("Tools/Blender/generate_settlement_expansions.py")
        for building in (
            '"HerbalistHouse", 0,-14,"shop"',
            '"ForgeWorkshop", 12,-9,"workshop"',
            '"ProvisionerLodge", 0,-14,"shop"',
            '"MireHerbalist", 24,4,"home"',
            '"ArmourerRefuge", -13,-2,"workshop"',
        ):
            self.assertIn(building, settlements)

        population_composer = read("godot/Scripts/World/RegionPopulationComposer.cs")
        assert "ShopkeeperInteriorFillLight_" in population_composer
        assert "Position = merchant.Position + new Vector3(0f, 2.65f, 0f)" in population_composer
        assert "LightEnergy = .32f" in population_composer
        assert "OmniRange = 4.75f" in population_composer
        assert "ShadowEnabled = false" in population_composer
        assert "ResolveMerchantInteriorLightColor(region.Id)" in population_composer
        assert '"ember_scar" => new Color(1f, .48f, .24f)' in population_composer
        assert '"frostveil" => new Color(.58f, .79f, 1f)' in population_composer
        assert '"drowned_mire" => new Color(.48f, .92f, .78f)' in population_composer
        assert '"hollow_citadel" => new Color(.78f, .56f, 1f)' in population_composer

if __name__ == "__main__":
    unittest.main()
