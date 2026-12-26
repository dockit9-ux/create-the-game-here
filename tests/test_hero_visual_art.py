import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class HeroVisualArtTests(unittest.TestCase):
    def test_blender_generator_authors_curved_bone_weighted_armour_and_cloth(self):
        source = read("godot/art/source/generate_eotr_assets.py")
        self.assertIn("def add_shield_panel(", source)
        self.assertIn("bmesh.ops.recalc_face_normals", source)
        self.assertIn("def plate(name, center, width, height, depth, material, bone", source)
        self.assertIn("Chestplate_Sculpted_Cuirass", source)
        self.assertIn("Pauldron_CrownShell", source)
        self.assertIn("Forearm_SculptedShell", source)
        self.assertIn("Thigh_SculptedShell", source)
        self.assertIn("Greave_SculptedShell", source)
        self.assertIn("Boot_ToeGuard", source)
        self.assertIn('object_name + "_Cloth_Mantle"', source)
        self.assertIn('cloth_panel("Split_Tabard_L"', source)
        self.assertIn('cloth_panel("Shoulder_Drape_L"', source)
        self.assertIn('mesh["eotr_hero_armor_detail_count"]', source)
        self.assertIn('mesh["eotr_hero_cloth_detail_count"]', source)

    def test_player_transformation_switch_releases_temporary_packed_scene_wrapper(self):
        player = read("godot/Scripts/Actors/PlayerCharacter.cs")
        start = player.index("public void ApplyFormVisual(string formId)")
        end = player.index("private void OnEquippedWeaponChanged()", start)
        method = player[start:end]
        self.assertIn("PackedScene? packed = GD.Load<PackedScene>(resourcePath)", method)
        self.assertIn("model = packed?.Instantiate<Node3D>()", method)
        self.assertIn("packed?.Dispose()", method)
        self.assertLess(method.index("model = packed?.Instantiate<Node3D>()"), method.index("packed?.Dispose()"))
        self.assertIn("CommitExclusiveImportedForm(visual, model)", method)

    def test_hero_workflow_is_branch_safe_and_rejects_low_detail_assets(self):
        workflow = read(".github/workflows/blender-godot-hero-animation.yml")
        self.assertIn("feature/aaa-interiors-five-region-production", workflow)
        self.assertIn("ref: ${{ github.ref_name }}", workflow)
        self.assertIn('git push origin "HEAD:$GITHUB_REF_NAME"', workflow)
        self.assertIn('hero.get("armor_detail_count", 0) >= 24', workflow)
        self.assertIn('hero.get("cloth_detail_count", 0) >= 4', workflow)
        self.assertIn('hero["vertices"] >= 9000', workflow)
        self.assertIn('hero["triangles"] >= 18000', workflow)


if __name__ == "__main__":
    unittest.main()
