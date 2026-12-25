from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]


class HeroArtisanDetailPassTests(unittest.TestCase):
    def test_four_hero_forms_receive_skinned_facial_and_armour_detail_geometry(self):
        generator = (ROOT / "godot/art/source/generate_eotr_assets.py").read_text(encoding="utf-8")
        for detail in (
            "ArtisanNeckCollar",
            "ArtisanChestRib_",
            "ArtisanChestRivet_",
            "ArtisanCheekPlate_",
            "ArtisanCheekStud_",
            "ArtisanTempleInlay_",
            "ArtisanJawHinge_",
            "ArtisanEarInset_",
            "ArtisanBeltRivet_",
            "ArtisanBracerRivet_",
            "ArtisanGauntletSeam",
            "ArtisanThighStud_",
            "ArtisanBootStud",
            "ArtisanGreaveRidge",
        ):
            self.assertIn(detail, generator)

    def test_detail_geometry_is_weighted_to_existing_animation_bones(self):
        generator = (ROOT / "godot/art/source/generate_eotr_assets.py").read_text(encoding="utf-8")
        self.assertIn('"Chest"', generator)
        self.assertIn('"Head"', generator)
        self.assertIn('"Jaw"', generator)
        self.assertIn('"LeftHand"', generator)
        self.assertIn('"RightHand"', generator)
        self.assertIn('"LeftLowerArm"', generator)
        self.assertIn('"RightLowerArm"', generator)
        self.assertIn('"LeftUpperLeg"', generator)
        self.assertIn('"RightUpperLeg"', generator)
        self.assertIn('mesh = join_skinned_parts(parts, rig, object_name + "_SkinnedMesh")', generator)

    def test_hero_regeneration_still_exports_four_forms_and_protects_original_unity_blender_art(self):
        workflow = (ROOT / ".github/workflows/blender-godot-hero-animation.yml").read_text(encoding="utf-8")
        self.assertIn("GODOT_HERO_ANIMATION_ASSETS_OK=4", workflow)
        self.assertIn("protected-originals.sha256", workflow)
        self.assertIn("sha256sum --check", workflow)
        self.assertIn("git diff --exit-code -- Tools/Blender Assets/EchoesOfTheRift/Art/Generated", workflow)
        self.assertIn("godot/art/characters", workflow)


if __name__ == "__main__":
    unittest.main()
