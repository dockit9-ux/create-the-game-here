import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class HeroVisualDetailLayerTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.layer = read("godot/Scripts/Actors/HeroVisualDetailLayer.cs")
        cls.driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        cls.shader = read("godot/shaders/eotr_hero_cloth_wind.gdshader")
        cls.weather = read("godot/Scripts/World/RegionalWeatherFx.cs")

    def test_detail_layer_attaches_cloth_and_armour_to_the_preserved_humanoid_bones(self):
        self.assertIn("new BoneAttachment3D", self.layer)
        self.assertIn('CreateAttachment(skeleton, "Chest"', self.layer)
        self.assertIn('CreateAttachment(skeleton, "Hips"', self.layer)
        self.assertIn('"Neck", "NeckGuard", 0', self.layer)
        self.assertIn('"LeftUpperArm", "Bicep_L", -1', self.layer)
        self.assertIn('"RightUpperArm", "Bicep_R", 1', self.layer)
        self.assertIn('"LeftHand", "Gauntlet_L", -1', self.layer)
        self.assertIn('"RightHand", "Gauntlet_R", 1', self.layer)

    def test_layer_does_not_duplicate_existing_blender_face_and_armour(self):
        for duplicate in ("AAA_EyeSclera_", "AAA_EyeIris_", "AAA_OuterPauldron_",
                          "AAA_ForearmShell_", "AAA_ShinShell_", "AAA_ChestSigil"):
            self.assertNotIn(duplicate, self.layer)
        self.assertIn("imported", self.layer)
        self.assertIn("original armour", self.layer)
        self.assertIn("skeleton", self.layer)

    def test_all_four_forms_use_the_shared_identity_palette_and_keep_distinct_drape_profiles(self):
        profiles = read("godot/Scripts/Actors/HeroPresentationProfiles.cs")
        for form in ("wildheart_ascension", "astral_ascendant", "rift_sovereign"):
            self.assertIn(f'"{form}"', profiles)
        self.assertIn("HeroPresentationProfiles.Get(form)", self.layer)
        self.assertIn('"rift_sovereign" => new Color(.065f, .025f, .12f)', self.layer)
        self.assertIn('"astral_ascendant" => new Color(.075f, .12f, .27f)', self.layer)
        self.assertIn('"wildheart_ascension" => new Color(.12f, .24f, .075f)', self.layer)
        self.assertIn('"rift_sovereign" => 1.48f', self.layer)
        self.assertIn('"astral_ascendant" => 1.34f', self.layer)
        self.assertIn('"wildheart_ascension" => 1.18f', self.layer)

    def test_adds_vertical_back_mantle_and_hanging_waist_panels(self):
        self.assertIn("AAA_BackMantle_GPUWind", self.layer)
        self.assertIn("AAA_HangingWaistMantle_GPUWind", self.layer)
        self.assertIn("CreateBackMantle", self.layer)
        self.assertIn("CreateWaistMantle", self.layer)
        self.assertIn("Local -Y drapes down, +Z is behind the hero", self.layer)
        self.assertIn("float y = .13f - v * length", self.layer)

    def test_weather_controller_updates_the_cloth_wind_group(self):
        self.assertIn('AddToGroup("hero_cloth_wind", true)', self.layer)
        self.assertIn('GetNodesInGroup("hero_cloth_wind")', self.weather)
        self.assertIn("ApplyClothWindParameters", self.weather)

    def test_cloth_is_gpu_vertex_animated_without_cpu_vertex_writes(self):
        self.assertIn("eotr_hero_cloth_wind.gdshader", self.layer)
        self.assertIn("VERTEX.x +=", self.shader)
        self.assertIn("VERTEX.y +=", self.shader)
        self.assertIn("wind_direction", self.shader)
        self.assertIn("wind_frequency", self.shader)
        self.assertIn("gust_strength", self.shader)
        self.assertIn("TIME * wind_speed", self.shader)
        self.assertNotIn("SetVertex", self.layer)
        self.assertNotIn("SetVertex", self.shader)

    def test_animation_driver_keeps_original_tree_and_adds_details(self):
        self.assertIn("HeroVisualDetailLayer.Apply", self.driver)
        self.assertIn("BuildAnimationTree(originalModel)", self.driver)
        self.assertIn("SetupFootPlacementIK(originalModel)", self.driver)
        self.assertIn("public int VisualDetailPieceCount", self.driver)

    def test_visual_layer_does_not_destroy_or_replace_original_actor_resources(self):
        self.assertNotIn("QueueFree", self.layer)
        self.assertNotIn("queue_free", self.layer)
        self.assertIn("Skeleton3D", self.layer)
        self.assertIn("BoneAttachment3D", self.layer)



    def test_final_hero_finish_contains_dorsal_plates_hand_gauntlets_gorget_and_limb_rivets(self):
        for feature in (
            'case "NeckGuard":',
            'case "Bicep_L":',
            'case "Bicep_R":',
            'case "Gauntlet_L":',
            'case "Gauntlet_R":',
            "dorsal spine finish",
            "Eight fasteners and a three-piece dorsal spine finish",
            'case "Greave_L":',
            'case "Greave_R":',
            'case "Thigh_L":',
            'case "Crest":',
        ):
            self.assertIn(feature, self.layer)
        self.assertIn("CreateLayeredArmourMaterial(importedArmour, identity, form)", self.layer)
        self.assertIn("MaterialOverride = material", self.layer)

    def test_runtime_hero_acceptance_requires_all_sixteen_layered_armour_groups(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("animationDriver.VisualArmorPieceCount >= 16", runner)
        self.assertIn('eotr_aaa_armor_layer", armorPieceCount >= 16', self.layer)

if __name__ == "__main__":
    unittest.main()
