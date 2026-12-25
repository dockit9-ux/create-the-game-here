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


    def test_hollow_citadel_retains_an_animated_mobile_rift_portal_even_when_fbx_joining_loses_names(self):
        importer = (ROOT / "godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs").read_text(encoding="utf-8")
        generator = (ROOT / "Tools/Blender/generate_aaa_region_expansions.py").read_text(encoding="utf-8")
        self.assertIn('portal_surface.name = "Citadel_RiftGate_PortalSurface"', generator)
        self.assertIn('"EOTR_HollowCitadel_RiftPortal"', generator)
        self.assertIn('identity.Contains("RiftPortal"', importer)
        self.assertIn('identity.Contains("PortalSurface"', importer)
        self.assertIn('portalExpected && riftPortalSurfaces == 0', importer)
        self.assertIn('Name = "Citadel_RiftGate_PortalSurface"', importer)
        self.assertIn('Mesh = new PlaneMesh { Size = new Vector2(15.05f, 15.05f) }', importer)
        self.assertIn('ResourceName = "EOTR_HollowCitadel_RiftPortal_Mobile_Fallback"', importer)
        self.assertIn('portalSurface.AddToGroup("world_rift_portal", true)', importer)
        self.assertIn('root.SetMeta("eotr_rift_portal_surface_count", riftPortalSurfaces)', importer)
        self.assertIn('portalExpected && riftPortalSurfaces == 0', importer)

if __name__ == "__main__":
    unittest.main()
