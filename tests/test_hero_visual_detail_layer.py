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

    def test_detail_layer_uses_the_preserved_skeleton_and_named_bone_attachments(self):
        self.assertIn("new BoneAttachment3D", self.layer)
        for bone in ("Head", "Chest", "Hips"):
            self.assertIn(f'Attach(skeleton, "{bone}")', self.layer)
        for bone in ("LeftShoulder", "RightShoulder", "LeftLowerArm",
                     "RightLowerArm", "LeftLowerLeg", "RightLowerLeg"):
            self.assertIn(f'("{bone}",', self.layer)

    def test_all_four_forms_have_unique_palettes_and_mantle_profiles(self):
        for form in ("wildheart_ascension", "astral_ascendant", "rift_sovereign"):
            self.assertIn(f'"{form}" => new(', self.layer)
        self.assertIn('form == "rift_sovereign" ? 1.28f', self.layer)
        self.assertIn('form == "astral_ascendant" ? 1.18f', self.layer)
        self.assertIn('form == "wildheart_ascension"', self.layer)

    def test_adds_face_chest_armour_waist_and_cloth_detail_geometry(self):
        for item in ("AAA_EyeSclera_", "AAA_EyeIris_", "AAA_NoseBridge",
                     "AAA_OuterPauldron_", "AAA_ForearmShell_", "AAA_ShinShell_",
                     "AAA_SkirtPanel_", "AAA_WindAnimatedClothMantle",
                     "AAA_ChestSigil", "AAA_MantleCollar"):
            self.assertIn(item, self.layer)

    def test_cloth_is_gpu_vertex_animated_without_cpu_vertex_writes(self):
        self.assertIn("eotr_hero_cloth_wind.gdshader", self.layer)
        self.assertIn("VERTEX.x +=", self.shader)
        self.assertIn("VERTEX.y +=", self.shader)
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


if __name__ == "__main__":
    unittest.main()
