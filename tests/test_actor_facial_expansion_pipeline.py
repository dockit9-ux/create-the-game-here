import hashlib
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class ActorFacialExpansionPipelineTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.generator = read("Tools/Blender/generate_actor_expansions_aaa.py")
        cls.sync_source = read("Tools/Blender/sync_godot_actor_expansions.py")
        spec = importlib.util.spec_from_file_location(
            "sync_godot_actor_expansions",
            ROOT / "Tools/Blender/sync_godot_actor_expansions.py",
        )
        cls.sync_module = importlib.util.module_from_spec(spec)
        assert spec and spec.loader
        spec.loader.exec_module(cls.sync_module)

    def test_every_enemy_boss_npc_and_merchant_gets_separate_facial_control_bones(self):
        for bone in (
            '"Jaw"', '"Eye_L"', '"Eye_R"', '"Brow_L"', '"Brow_R"',
            '"Eyelid_L"', '"Eyelid_R"',
        ):
            self.assertIn(bone, self.generator)
        self.assertIn("add_actor_facial_rig(rig, height)", self.generator)
        self.assertIn("bone.parent = head", self.generator)
        self.assertIn("bone.use_deform = True", self.generator)

    def test_actor_faces_are_built_from_individually_weighted_eye_mouth_and_cheek_parts(self):
        for feature in (
            "EyeSocket_", "EyeSclera_", "EyeIris_", "EyePupil_",
            "EyeCatchlight_", "UpperEyelid_", "BrowRidge_",
            "NoseBridge", "NoseTip", "MouthCavity", "UpperLip",
            "LowerLip", "CheekPlate_", "TempleInlay_",
        ):
            self.assertIn(feature, self.generator)
        self.assertIn('"Eye_"+side', self.generator)
        self.assertIn('"Eyelid_"+side', self.generator)
        self.assertIn('"Brow_"+side', self.generator)
        self.assertIn('"Jaw"', self.generator)

    def test_armor_detail_pass_adds_weighted_panel_seams_rivets_and_biome_inlays(self):
        for feature in (
            "ChestRivet_", "ChestSeam_", "ShoulderFastener_",
            "BracerRivet_", "KneeFastener_", "GreaveInlay_",
            "BeltBuckle", "BuckleCore",
        ):
            self.assertIn(feature, self.generator)
        self.assertIn("Style-specific hair/crest treatment", self.generator)

    def test_final_artistic_finish_adds_tailored_costumes_and_five_bespoke_boss_silhouettes(self):
        for feature in (
            "def add_actor_artistic_finish(",
            "_Tailcoat_Left", "_Tailcoat_Right", "_RaisedCollar",
            "_LayeredBelt_Upper", "_HipPouch_", "_LamellarRib_",
            "_CombatTasset_", "_ProfessionMedallion",
            "_VerdantAntlerBase_", "_FurnaceVent_", "_GlacierCrownShard_",
            "_OracleMaskHorn_", "_VoidCrownSpire_", "_VoidMantleWing_",
            "_BackSpinePlate_", "_BootToeGuard_", "_CoatHemPiping_",
            "_HunterQuiver", "_WatcherSpyglass", "_KeeperKeyRing", "_TradeScalePost",
            "eotr_artistic_detail_count", "eotr_artistic_finish_version",
        ):
            self.assertIn(feature, self.generator)
        self.assertIn("add_actor_artistic_finish(", self.generator)
        self.assertIn('"artistic_detail_count":int(mesh.get("eotr_artistic_detail_count",0))', self.generator)
        self.assertIn('"artistic_finish_version":int(mesh.get("eotr_artistic_finish_version",0))', self.generator)
        self.assertIn('minimum_details = {"enemy": 35, "boss": 48, "npc": 30, "merchant": 30}', self.generator)
        self.assertIn("role = style.lower()", self.generator)
        for role in ("herbalist", "cartographer", "blacksmith", "potter", "weaver", "ferryman", "lantern"):
            self.assertIn(role, self.generator)

    def test_godot_actor_mirror_rejects_derivatives_without_final_artistic_detail_acceptance(self):
        sync = self.sync_source
        self.assertIn("MINIMUM_ARTISTIC_DETAIL_COUNTS", sync)
        self.assertIn("finish_version < 2", sync)
        self.assertIn("detail_count < minimum_details", sync)

    def test_facial_blink_anger_and_surprise_export_real_pose_tracks(self):
        for clip in ('"Facial_Blink"', '"Facial_Anger"', '"Facial_Surprise"'):
            self.assertIn("art.add_action(rig, " + clip, self.generator)
        self.assertIn('"Eyelid_L": (0, 0, -72)', self.generator)
        self.assertIn('"Brow_L": (0, 0, -18)', self.generator)
        self.assertIn('"Jaw": (0, 0, -22)', self.generator)

    def test_npc_and_merchant_talk_animation_moves_the_jaw(self):
        talk = self.generator.split('art.add_action(rig, "Talk"', 1)[1].split(
            'art.add_action(rig, "Work"', 1
        )[0]
        self.assertIn('"Jaw":(0,0,-9)', talk)
        self.assertIn('"Talk" not in clips', self.generator)

    def test_export_manifest_refuses_models_without_the_facial_rig_and_expression_set(self):
        self.assertIn("required_face_bones", self.generator)
        self.assertIn("required_face_clips", self.generator)
        self.assertIn('"facial_bones":sorted(required_face_bones)', self.generator)
        self.assertIn('"facial_clips":sorted(required_face_clips)', self.generator)
        self.assertIn('record["bones"] < 27', self.generator)
        self.assertIn('record["vertices"] < 900', self.generator)
        self.assertIn('record["artistic_finish_version"] < 2', self.generator)
        self.assertIn('record["artistic_detail_count"] < minimum_details', self.generator)

    def test_sync_updates_only_godot_derivatives_and_preserves_unity_source_provenance(self):
        self.assertIn('"godot/art"', self.sync_source)
        self.assertIn('"regenerated_godot_derivative"', self.sync_source)
        self.assertIn("Keep the Unity source byte count and blob hash", self.sync_source)
        self.assertNotIn("Assets/EchoesOfTheRift/Art/Generated/Actors", self.sync_source)

    def test_sync_copies_all_33_actor_derivatives_and_refreshes_transfer_hashes(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            batch = root / "batch"
            batch.mkdir()
            family_counts = {"enemy": 10, "boss": 5, "npc": 13, "merchant": 5}
            family_dirs = {
                "enemy": "Enemies", "boss": "Bosses",
                "npc": "NPCs", "merchant": "Merchants",
            }
            actor_records = []
            transfer_records = []
            serial = 0
            for family, count in family_counts.items():
                for index in range(count):
                    serial += 1
                    name = f"EOTR_{family}_{serial:02d}.fbx"
                    source_dir = batch / family_dirs[family]
                    source_dir.mkdir(parents=True, exist_ok=True)
                    source = source_dir / name
                    source.write_bytes((f"actor-{family}-{serial}-").encode() + b"x" * 5000)
                    digest = hashlib.sha256(source.read_bytes()).hexdigest()
                    destination_family = {
                        "enemy": "enemies", "boss": "bosses",
                        "npc": "npcs", "merchant": "merchants",
                    }[family]
                    godot_path = f"godot/art/{destination_family}/{name}"
                    actor_records.append({
                        "id": f"{family}-{serial}",
                        "name": name[:-4],
                        "display": name[:-4],
                        "family": family,
                        "path": f"{family_dirs[family]}/{name}",
                        "vertices": 1200,
                        "triangles": 1800,
                        "artistic_detail_count": {
                            "enemy": 40, "boss": 55, "npc": 36, "merchant": 36
                        }[family],
                        "artistic_finish_version": 2,
                        "bones": 27,
                        "deforming_bones": 26,
                        "clips": [
                            "Idle", "Walk", "Run", "Facial_Blink",
                            "Facial_Anger", "Facial_Surprise",
                        ] + (["Talk"] if family in {"npc", "merchant"} else []),
                        "facial_bones": sorted(self.sync_module.REQUIRED_FACIAL_BONES),
                        "facial_clips": sorted(self.sync_module.REQUIRED_FACIAL_CLIPS),
                        "style": "test",
                        "sha256": digest,
                    })
                    transfer_records.append({
                        "unity_path": f"Assets/original/{name}",
                        "godot_path": godot_path,
                        "bytes": 6000,
                        "git_blob_sha1": "original-source-hash",
                        "transfer_mode": "byte_identical",
                    })

            (batch / "EOTR_Actor_Expansion_Manifest.json").write_text(
                json.dumps({
                    "project": "ECHOES OF THE RIFT",
                    "source_region_master": "original-source.blend",
                    "actors": actor_records,
                }),
                encoding="utf-8",
            )
            transfer_file = root / "godot/metadata/GODOT_ASSET_TRANSFER.json"
            transfer_file.parent.mkdir(parents=True)
            transfer_file.write_text(json.dumps({
                "verified_binary_assets": {
                    "fbx": {
                        "unity_count": 33,
                        "godot_count": 33,
                        "byte_identical_count": 33,
                        "regenerated_derivative_count": 0,
                        "assets": transfer_records,
                    }
                }
            }), encoding="utf-8")

            result = self.sync_module.synchronize(root, batch)
            self.assertEqual(result["actors"], 33)
            self.assertEqual(result["enemies"], 10)
            self.assertEqual(result["bosses"], 5)
            self.assertEqual(result["npcs"], 13)
            self.assertEqual(result["merchants"], 5)
            self.assertEqual(result["byte_identical_fbx"], 0)
            self.assertEqual(result["regenerated_derivative_fbx"], 33)

            output_manifest = json.loads(
                (root / "godot/art/EOTR_Godot_Actor_Expansion_Manifest.json").read_text()
            )
            self.assertEqual(output_manifest["actor_count"], 33)
            self.assertEqual(len(output_manifest["actors"]), 33)
            self.assertTrue(all(item["godot_sha256"] for item in output_manifest["actors"]))

            transfer = json.loads(transfer_file.read_text())
            items = transfer["verified_binary_assets"]["fbx"]["assets"]
            self.assertTrue(all(
                item["transfer_mode"] == "regenerated_godot_derivative"
                for item in items
            ))
            self.assertTrue(all(item["godot_git_blob_sha1"] for item in items))
            self.assertTrue(all(item["git_blob_sha1"] == "original-source-hash" for item in items))

            actor_records[0]["artistic_detail_count"] = 0
            (batch / "EOTR_Actor_Expansion_Manifest.json").write_text(
                json.dumps({
                    "project": "ECHOES OF THE RIFT",
                    "source_region_master": "original-source.blend",
                    "actors": actor_records,
                }),
                encoding="utf-8",
            )
            with self.assertRaisesRegex(ValueError, "final costume/signature detail acceptance failed"):
                self.sync_module.synchronize(root, batch)


if __name__ == "__main__":
    unittest.main()
