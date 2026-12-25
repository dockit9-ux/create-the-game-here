from pathlib import Path
import unittest


ROOT = Path(__file__).resolve().parents[1]


def read(relative: str) -> str:
    return (ROOT / relative).read_text(encoding="utf-8")


class AdditiveRegionInteriorTests(unittest.TestCase):
    def test_obsidian_mine_is_an_open_furnished_interior_not_a_solid_dark_block(self):
        source = read("Tools/Blender/generate_aaa_region_expansions.py")
        self.assertIn('Ember_ObsidianMine_Threshold', source)
        self.assertIn('Ember_ObsidianMine_Interior', source)
        self.assertIn('Ember_ObsidianMine_InteriorRoof', source)
        self.assertIn('Ember_ObsidianMine_OreRack_', source)
        self.assertIn('Ember_ObsidianMine_OreShelf_', source)
        self.assertIn('Ember_ObsidianMine_CrystalLamp_', source)
        self.assertNotIn('Ember_ObsidianMine_DarkEntrance', source)

    def test_hollow_keep_is_a_walk_in_throne_hall_with_static_shell_collision(self):
        source = read("Tools/Blender/generate_aaa_region_expansions.py")
        for token in (
            "HollowKeep_Interior_Floor",
            "HollowKeep_Interior_RoofWing_",
            "HollowKeep_Interior_EntryThreshold",
            "HollowKeep_Interior_ThroneDais",
            "HollowKeep_Interior_ThroneSeat",
            "HollowKeep_Interior_ArchiveShelf_",
            "HollowKeep_Interior_ArchiveVolume_",
            "HollowKeep_Interior_MapTable",
            "HollowKeep_Interior_RuneBanner_",
        ):
            self.assertIn(token, source)
        self.assertNotIn('primitive_cube("HollowKeep_Main"', source)
        self.assertNotIn('primitive_cube("HollowKeep_Gate"', source)
        self.assertIn('"HollowKeep_Interior_FrontWall_"', source)
        self.assertIn('"HollowKeep_Interior_OpenDoorLeaf"', source)

    def test_frostveil_observatory_has_a_furnished_enterable_shelter(self):
        source = read("Tools/Blender/generate_aaa_region_expansions.py")
        for token in (
            "Frostveil_ObservatoryShelter_Foundation",
            "Frostveil_ObservatoryShelter_Post",
            "Frostveil_ObservatoryShelter_Roof",
            "Frostveil_ObservatoryShelter_Threshold",
            "Frostveil_ObservatoryShelter_Interior",
            "Frostveil_ObservatoryShelter_StarChart",
            "Frostveil_ObservatoryShelter_SpecimenCase",
            "Frostveil_ObservatoryShelter_TelescopeTube",
            "Frostveil_ObservatoryShelter_Route_",
        ):
            self.assertIn(token, source)

    def test_citadel_collision_scope_describes_the_open_throne_hall(self):
        source = read("Tools/Blender/generate_aaa_region_expansions.py")
        self.assertIn('"HollowKeep_Interior_EntryThreshold"', source)
        self.assertIn('"HollowKeep_Interior_ThroneDais"', source)
        self.assertIn('"hollow_citadel": "terrain, curtain walls, towers, throne hall interior', source)

    def test_new_static_room_shells_are_in_the_region_collision_allowlists(self):
        source = read("Tools/Blender/generate_aaa_region_expansions.py")
        for token in (
            "Ember_ObsidianMine_Threshold",
            "Ember_ObsidianMine_Interior_FrontWall_",
            "Ember_ObsidianMine_Interior_SideWall_",
            "Ember_ObsidianMine_Interior_RearWall_",
            "Ember_ObsidianMine_Interior_OpenDoorLeaf",
            "Ember_ObsidianMine_InteriorRoof",
            "Frostveil_ObservatoryShelter_Foundation",
            "Frostveil_ObservatoryShelter_Post",
            "Frostveil_ObservatoryShelter_Interior_FrontWall_",
            "Frostveil_ObservatoryShelter_Interior_SideWall_",
            "Frostveil_ObservatoryShelter_Interior_RearWall_",
            "Frostveil_ObservatoryShelter_Interior_OpenDoorLeaf",
            "Frostveil_ObservatoryShelter_Roof",
        ):
            self.assertIn(token, source)
        self.assertIn('"ember_scar": "terrain, basalt ribs', source)
        self.assertIn('"frostveil": "terrain, glacier peaks', source)

    def test_existing_region_batch_contract_remains_eighty_fbx_outputs(self):
        source = read(".github/workflows/blender-region-expansion.yml")
        self.assertIn("assert len(manifest[\"assets\"]) == 80", source)
        self.assertIn("feature/aaa-main-campaign-five-region-arc", source)
        self.assertIn("generate_aaa_region_expansions.py", source)


if __name__ == "__main__":
    unittest.main()
