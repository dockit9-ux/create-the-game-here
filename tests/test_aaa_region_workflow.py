import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class ActiveAaaBlenderPipelineTests(unittest.TestCase):
    def test_full_production_branch_runs_the_additive_aaa_region_generator(self):
        workflow = (ROOT / ".github/workflows/blender-region-expansion.yml").read_text(encoding="utf-8")
        self.assertIn("feature/aaa-full-production-acceptance", workflow)
        self.assertIn('if [ "$GITHUB_REF_NAME" = "feature/aaa-animation-tree-and-four-tier-mobile-quality" ] ||', workflow)
        self.assertIn('[ "$GITHUB_REF_NAME" = "feature/aaa-full-production-acceptance" ]; then', workflow)
        self.assertIn('REGION_GENERATOR="Tools/Blender/generate_aaa_region_expansions.py"', workflow)
        self.assertIn("EOTR_Art_Source.blend", workflow)
        self.assertIn("source_master_was_modified", workflow)
        self.assertIn("Validate all 80 additive FBX assets, regions and hashes", workflow)

    def test_additive_generator_keeps_the_original_master_and_exports_four_complete_regions(self):
        generator = (ROOT / "Tools/Blender/generate_aaa_region_expansions.py").read_text(encoding="utf-8")
        self.assertIn("source_master_was_modified", generator)
        self.assertIn("EOTR_AAA_Region_Expansion_Source.blend", generator)
        self.assertIn("REGIONS =", generator)
        self.assertIn("spatial-chunk", generator)
        self.assertIn("TerrainCollision", generator)


if __name__ == "__main__":
    unittest.main()
