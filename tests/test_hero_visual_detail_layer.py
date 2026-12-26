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

    def test_cloth_detail_layer_attaches_to_original_chest_and_hips_bones(self):
        self.assertIn("new BoneAttachment3D", self.layer)
        self.assertIn('CreateAttachment(skeleton, "Chest"', self.layer)
        self.assertIn('CreateAttachment(skeleton, "Hips"', self.layer)

    def test_armour_inlay_layer_uses_only_bones_from_the_preserved_hero_rig(self):
        for bone in (
            "Head", "Neck", "Chest", "Hips",
            "LeftShoulder", "RightShoulder",
            "LeftLowerArm", "RightLowerArm",
            "LeftLowerLeg", "RightLowerLeg", "LeftFoot", "RightFoot",
        ):
            self.assertIn(f'"{bone}"', self.layer)
        self.assertIn("BoneAttachment3D? Attachment(string bone)", self.layer)
        self.assertIn("CreateAttachment(", self.layer)
        self.assertIn('skeleton, bone, "EOTR_AAA_Armor_" + bone)', self.layer)
        self.assertIn("public static int ApplyArmor(", self.layer)
        self.assertIn("eotr_aaa_armor_detail_piece_count", self.layer)
        self.assertIn("AddNeckRing()", self.layer)
        self.assertIn("AAA_ArmorDetail_ArticulatedNeckRing", self.layer)
        self.assertIn("CastShadow = GeometryInstance3D.ShadowCastingSetting.Off", self.layer)

    def test_armour_inlay_layer_has_a_bounded_mobile_detail_budget(self):
        driver = self.driver
        self.assertIn("ArmorDetailPieceCount", driver)
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("animationDriver.ArmorDetailPieceCount >= 14", runner)
        self.assertIn("hasBoneAttachedArmourDetailLayer", runner)

    def test_layer_does_not_duplicate_existing_blender_face_and_armour(self):
        for duplicate in ("AAA_EyeSclera_", "AAA_EyeIris_", "AAA_OuterPauldron_",
                          "AAA_ForearmShell_", "AAA_ShinShell_", "AAA_ChestSigil"):
            self.assertNotIn(duplicate, self.layer)
        self.assertIn("original face, armour, ornaments, weapon and rig", self.layer)

    def test_base_protagonist_has_its_own_neutral_visual_palette(self):
        self.assertIn('value.Contains("base", StringComparison.Ordinal)', self.layer)
        self.assertIn('"base" => new(', self.layer)
        self.assertIn('new Color(.64f, .69f, .76f)', self.layer)
        self.assertIn('base_woven_warden_sweep', read("godot/art/source/generate_eotr_assets.py"))

    def test_all_four_forms_have_unique_cloth_palettes_and_drape_profiles(self):
        for form in ("wildheart_ascension", "astral_ascendant", "rift_sovereign"):
            self.assertIn(f'"{form}" => new(', self.layer)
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
        self.assertIn("HeroVisualDetailLayer.ApplyArmor", self.driver)
        self.assertIn("BuildAnimationTree(originalModel)", self.driver)
        self.assertIn("SetupFootPlacementIK(originalModel)", self.driver)
        self.assertIn("public int VisualDetailPieceCount", self.driver)
        self.assertIn("public int ArmorDetailPieceCount", self.driver)

    def test_visual_layer_does_not_destroy_or_replace_original_actor_resources(self):
        self.assertNotIn("QueueFree", self.layer)
        self.assertNotIn("queue_free", self.layer)
        self.assertIn("Skeleton3D", self.layer)
        self.assertIn("BoneAttachment3D", self.layer)


if __name__ == "__main__":
    unittest.main()
