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

    def test_base_protagonist_is_a_fifth_independent_asset_not_a_transformation(self):
        source = read("godot/art/source/generate_eotr_assets.py")
        self.assertIn("FORM_SPECS = (", source)
        self.assertIn('"RiftAwakening"', source)
        self.assertIn('"WildheartAscension"', source)
        self.assertIn('"AstralAscendant"', source)
        self.assertIn('"RiftSovereign"', source)
        self.assertIn('BASE_HERO_SPEC = (', source)
        self.assertIn('"Base", "EOTR_Hero_Base"', source)
        self.assertIn('append_hero_asset(\n        manifest, output, hero_dir, BASE_HERO_SPEC, "base-character")', source)
        self.assertIn('record["role"] = "base_protagonist"', source)
        self.assertIn('record["form"] = form_name', source)
        self.assertIn('if len(manifest["assets"]) != 9:', source)
        self.assertIn('"Technique_BaseCounter"', source)

    def test_base_protagonist_has_neutral_gear_and_no_transformation_aura_silhouette(self):
        source = read("godot/art/source/generate_eotr_assets.py")
        self.assertIn('"Base": ((0.018, 0.022, 0.030, 1)', source)
        self.assertIn('aura_strength = 0.04 if form_name == "Base" else 3.2', source)
        self.assertIn('if form_name == "Base":', source)
        self.assertIn('Base_WardenBackplate', source)
        self.assertIn('Base_WardenChestMedallion', source)
        self.assertIn('Base_TravellerPauldron_', source)
        self.assertIn('Base_TravellerMantle', source)
        self.assertIn('"Base": "base_woven_warden_sweep"', source)

    def test_player_defaults_to_and_restores_the_independent_base_protagonist(self):
        player = read("godot/Scripts/Actors/PlayerCharacter.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn('if (string.IsNullOrWhiteSpace(GameState.Instance.ActiveForm))\n            ApplyBaseVisual();', player)
        self.assertIn('res://art/characters/EOTR_Hero_Base.fbx', player)
        self.assertIn('public void RestoreBaseVisual() => ApplyBaseVisual();', player)
        self.assertNotIn('? "rift_awakening" : GameState.Instance.ActiveForm', player)
        self.assertIn('HasSingleImportedHero(visual, "Base")', runner)
        self.assertIn('player.RestoreBaseVisual();', runner)
        self.assertIn('Technique_BaseCounter', runner)
        self.assertIn('Check(GameCatalog.Forms.Count == 4, "four_transformations");', runner)

    def test_post_import_policy_validates_the_base_signature_without_using_awakening_signature(self):
        post_import = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        self.assertIn('"Base" => "Technique_BaseCounter"', post_import)
        self.assertIn('"RiftAwakening" => "Technique_RiftBlast"', post_import)
        self.assertIn('"WildheartAscension" => "Finisher_Wildheart"', post_import)
        self.assertIn('"AstralAscendant" => "Technique_CelestialSpear"', post_import)
        self.assertIn('"RiftSovereign" => "Ultimate_VoidImpact"', post_import)

    def test_art_pipeline_requires_and_builds_the_independent_base_hero_scene(self):
        pipeline = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        workflow = read(".github/workflows/blender-godot-hero-animation.yml")
        self.assertIn('BaseHeroFileName = "EOTR_Hero_Base.fbx"', pipeline)
        self.assertIn('ResourceLoader.Exists(HeroFolder + BaseHeroFileName, "PackedScene")', pipeline)
        self.assertIn('BuildHeroDerivedScene(\n            "Base", BaseHeroFileName, BaseHeroSignatureClip)', pipeline)
        self.assertIn('private const string BaseHeroSignatureClip = "Technique_BaseCounter"', pipeline)
        self.assertIn('base_heroes = [', workflow)
        self.assertIn('base["role"] == "base_protagonist"', workflow)
        self.assertIn('base["path"] == "characters/EOTR_Hero_Base.fbx"', workflow)
        self.assertIn('GODOT_BASE_HERO_ASSET_OK', workflow)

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
