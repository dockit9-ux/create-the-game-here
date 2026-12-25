from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]


def read(relative: str) -> str:
    return (ROOT / relative).read_text(encoding="utf-8")


class ActorArtisanDetailPassTests(unittest.TestCase):
    def test_actor_pipeline_adds_layered_eyes_face_contours_and_profession_details(self):
        generator = read("Tools/Blender/generate_actor_expansions_aaa_detail_pass.py")
        original = read("Tools/Blender/generate_actor_expansions.py")
        self.assertNotIn("def add_artisan_actor_detail_pass", original)
        for detail in (
            "_FaceSocket_", "_FaceSclera_", "_FaceIris_", "_FacePupil_",
            "_FaceGlint_", "_UpperLid_", "_LowerLid_", "_CheekBone_",
            "_TempleStud_", "_NoseBridge", "_MouthLine", "_LowerLip",
            "_ArtisanCollar", "_ChestEngraving_", "_ChestRivet_",
            "_ForearmInset_", "_BracerRivet_", "_ThighInlay_",
            "_KneeRivet_", "_BootStud_", "_CoatButton_", "_GarmentSeam_",
            "_InsigniaFrame", "_CraftCharm_",
        ):
            self.assertIn(detail, generator)

    def test_actor_detail_pass_is_applied_before_skinned_mesh_join_for_every_actor_family(self):
        generator = read("Tools/Blender/generate_actor_expansions_aaa_detail_pass.py")
        call = generator.index("add_artisan_actor_detail_pass(",
                               generator.index("def create_actor_collection_actor"))
        mesh_join = generator.index("art.join_skinned_parts(parts,rig,", call)
        self.assertLess(call, mesh_join)
        self.assertIn('if family in ("enemy", "boss"):', generator)
        self.assertIn('if family == "boss":', generator)
        self.assertIn('else:\n        # Civilian and merchant craftsmanship', generator)
        for family in ('"enemy"', '"boss"', '"npc"', '"merchant"'):
            self.assertIn(f'export_actor(actor_id,display,{family}', generator)
        npc_actions_start = generator.index('if family in ("npc", "merchant"):')
        npc_actions_end = generator.index('if family == "merchant":', npc_actions_start)
        self.assertIn('"HitReact"', generator[npc_actions_start:npc_actions_end])

    def test_detail_geometry_uses_original_actor_bones_and_keeps_actor_asset_counts(self):
        generator = read("Tools/Blender/generate_actor_expansions_aaa_detail_pass.py")
        for bone in ('"Head"', '"Chest"', '"Hips"', '"LeftHand"',
                     '"RightHand"', '"LeftLowerArm"', '"RightLowerArm"',
                     '"LeftUpperLeg"', '"RightUpperLeg"'):
            self.assertIn(bone, generator)
        self.assertIn("expected=len(ENEMIES)+len(BOSSES)+len(NPCS)+len(MERCHANTS)", generator)
        self.assertIn('if record["vertices"]<700 or record["triangles"]<1000', generator)
        self.assertIn("source_region_master_modified", generator)

    def test_actor_export_workflow_verifies_33_assets_and_original_blender_masters(self):
        workflow = read(".github/workflows/blender-actor-art-pipeline.yml")
        for family, count in (("enemy", 10), ("boss", 5), ("npc", 13), ("merchant", 5)):
            self.assertIn(f'"{family}": {count}', workflow)
        self.assertIn("EOTR_RIGGED_ACTOR_DETAIL_PASS_OK=33", workflow)
        self.assertIn("protected-original-art.sha256", workflow)
        self.assertIn("sha256sum --check", workflow)
        self.assertIn("EOTR_Art_Source.blend", workflow)
        self.assertIn("EOTR_Region_Expansion_Source.blend", workflow)
        self.assertIn('ref: ${{ github.ref_name }}', workflow)


if __name__ == "__main__":
    unittest.main()
