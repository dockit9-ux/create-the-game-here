import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class ActorSculptedModelTests(unittest.TestCase):
    def test_actor_generator_builds_closed_uv_mapped_bone_weighted_panels(self):
        source = (ROOT / "godot/art/source/generate_actor_expansions.py").read_text(encoding="utf-8")
        self.assertIn("def add_actor_sculpted_panel(", source)
        self.assertIn("bmesh.ops.recalc_face_normals", source)
        self.assertIn('group = obj.vertex_groups.new(name=bone)', source)
        self.assertIn('uv_layer = mesh_data.uv_layers.new(name="ActorArmourUV")', source)
        self.assertIn('obj["eotr_actor_sculpted_panel"] = True', source)
        self.assertIn('mesh["eotr_actor_sculpted_armour_panel_count"]', source)

    def test_enemy_archetypes_have_real_sculpted_shells_and_a_quality_floor(self):
        source = (ROOT / "godot/art/source/generate_actor_expansions.py").read_text(encoding="utf-8")
        for name in ("ChestRibShell_", "PauldronCrown_", "ForearmShell_", "HipTasset_",
                     "ThighCrown_", "KneeShell_", "GreaveShell_", "FangPauldron",
                     "HunterRidge", "SiegeShoulder", "SiegeGreave", "RangerBracer",
                     "QuiverGuard", "WraithShard", "WraithRib", "ArcanistSigil",
                     "FocusGuard", "SkyrakeScale", "WingRootPlate", "LurkerCarapace",
                     "BurrowKnee", "GuardCrest", "GuardRib", "CorruptShard",
                     "RiftClawPlate"):
            self.assertIn(name, source)
        self.assertIn('record["sculpted_armour_panel_count"] < 16', source)
        self.assertIn('record["vertices"] < 11000', source)

    def test_five_bosses_have_region_specific_armour_and_original_cloth_panels(self):
        source = (ROOT / "godot/art/source/generate_actor_expansions.py").read_text(encoding="utf-8")
        for name in (
            '"prefix": "Verdant"', '"LeafPauldron"', '"RootGreave"', '"RootDrape"',
            '"prefix": "Infernal"', '"FlamePauldron"', '"AshTabard"',
            '"prefix": "Glacial"', '"IcePauldron"', '"MantlePanel"',
            '"prefix": "Mire"', '"CarapacePauldron"', '"OracleVeil"',
            '"prefix": "Sovereign"', '"VoidPauldron"', '"WingBlade"', '"VoidSash"'
        ):
            self.assertIn(name, source)
        self.assertIn('record["sculpted_armour_panel_count"] < 24', source)
        self.assertIn('record["sculpted_cloth_panel_count"] < 2', source)

    def test_actor_pipeline_runs_on_production_branch_without_cross_branch_pushes(self):
        workflow = (ROOT / ".github/workflows/blender-actor-expansion.yml").read_text(encoding="utf-8")
        self.assertIn("feature/aaa-interiors-five-region-production", workflow)
        self.assertIn('ref: ${{ github.ref_name }}', workflow)
        self.assertIn('git push origin "HEAD:$GITHUB_REF_NAME"', workflow)
        self.assertIn('actor.get("sculpted_armour_panel_count", 0) < 24', workflow)
        self.assertIn('actor.get("sculpted_armour_panel_count", 0) < 16', workflow)


if __name__ == "__main__":
    unittest.main()
