from __future__ import annotations

import subprocess
import json
from pathlib import Path
import unittest


ROOT = Path(__file__).resolve().parents[1]
TRANSFER_MANIFEST = ROOT / "godot/metadata/GODOT_ASSET_TRANSFER.json"


def git_blob_sha1(path: Path) -> str:
    result = subprocess.run(
        ["git", "hash-object", str(path)],
        check=True,
        capture_output=True,
        text=True,
    )
    return result.stdout.strip()


class GodotAssetTransferTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.manifest = json.loads(TRANSFER_MANIFEST.read_text(encoding="utf-8"))

    def _verify_pairs(self, key: str, expected_count: int) -> None:
        transfer = self.manifest["verified_binary_assets"][key]
        self.assertEqual(transfer["unity_count"], expected_count)
        self.assertEqual(transfer["godot_count"], expected_count)
        self.assertEqual(len(transfer["assets"]), expected_count)

        source_paths = set()
        destination_paths = set()
        identical_count = 0
        regenerated_count = 0
        for entry in transfer["assets"]:
            source = ROOT / entry.get("unity_path", entry.get("unity_source_path"))
            destination = ROOT / entry["godot_path"]
            self.assertTrue(source.is_file(), f"Missing Unity source: {source}")
            self.assertTrue(destination.is_file(), f"Missing Godot copy: {destination}")
            self.assertEqual(source.stat().st_size, entry["bytes"])
            self.assertEqual(git_blob_sha1(source), entry["git_blob_sha1"])

            destination_sha = git_blob_sha1(destination)
            transfer_mode = entry.get("transfer_mode", "byte_identical")
            if transfer_mode == "byte_identical":
                self.assertEqual(destination.stat().st_size, entry["bytes"])
                self.assertEqual(destination_sha, entry["git_blob_sha1"])
                identical_count += 1
            elif transfer_mode == "regenerated_godot_derivative":
                self.assertNotEqual(destination_sha, entry["git_blob_sha1"])
                self.assertEqual(destination.stat().st_size, entry["godot_bytes"])
                self.assertEqual(destination_sha, entry["godot_git_blob_sha1"])
                regenerated_count += 1
            else:
                self.fail(f"Unknown asset transfer mode for {destination}: {transfer_mode}")

            source_paths.add(source)
            destination_paths.add(destination)

        self.assertEqual(identical_count, transfer["byte_identical_count"])
        self.assertEqual(regenerated_count, transfer.get("regenerated_derivative_count", 0))
        self.assertEqual(identical_count + regenerated_count, expected_count)
        self.assertEqual(len(source_paths), expected_count)
        self.assertEqual(len(destination_paths), expected_count)

    def test_all_57_unity_fbx_sources_are_preserved_and_godot_derivatives_are_verified(self):
        self._verify_pairs("fbx", 57)
        transfer = self.manifest["verified_binary_assets"]["fbx"]
        self.assertEqual(
            transfer["byte_identical_count"] + transfer["regenerated_derivative_count"],
            57)
        generated_actor_manifest = (
            ROOT / "godot/art/source/EOTR_Godot_Actor_Expansion_Manifest.json")
        if generated_actor_manifest.is_file():
            actor_manifest = json.loads(
                generated_actor_manifest.read_text(encoding="utf-8"))
            self.assertEqual(len(actor_manifest["actors"]), 33)
            self.assertEqual(transfer["byte_identical_count"], 16)
            self.assertEqual(transfer["regenerated_derivative_count"], 41)
        else:
            self.assertEqual(transfer["byte_identical_count"], 49)
            self.assertEqual(transfer["regenerated_derivative_count"], 8)
        self.assertIn("Unity source FBX files", transfer["transfer_policy"])

    def test_all_three_blender_source_scenes_have_byte_identical_godot_copies(self):
        self._verify_pairs("blender_sources", 3)

    def test_unity_input_and_project_metadata_are_preserved_under_godot_metadata(self):
        for entry in self.manifest["unity_configuration_mirrors"]:
            source = ROOT / entry["source"]
            target = ROOT / entry["target"]
            self.assertTrue(source.is_file(), f"Missing Unity source metadata: {source}")
            self.assertTrue(target.is_file(), f"Missing Godot-side reference copy: {target}")
            self.assertEqual(source.read_bytes(), target.read_bytes())

    def test_godot_blender_generators_do_not_write_into_unity_asset_paths(self):
        for relative in self.manifest["blender_pipeline"]["godot_copies"]:
            script = ROOT / relative
            self.assertTrue(script.is_file(), f"Missing Godot Blender tool: {script}")
            text = script.read_text(encoding="utf-8")
            self.assertNotIn("Assets/EchoesOfTheRift/Art/Generated", text)
            self.assertNotIn("Tools/Blender/Generated/Source", text)
            self.assertIn('default="godot/art', text)

        validator = ROOT / self.manifest["blender_pipeline"]["read_only_validator"]
        self.assertTrue(validator.is_file())
        validator_text = validator.read_text(encoding="utf-8")
        self.assertIn("/godot/art/source/EOTR_Art_Source.blend", validator_text)
        self.assertIn("/Tools/Blender/Generated/Source/EOTR_Art_Source.blend", validator_text)

    def test_source_inventory_does_not_claim_absent_standalone_unity_assets(self):
        inventory = self.manifest["source_asset_inventory"]
        for group in (
            "separate_texture_maps", "separate_material_files", "prefab_files",
            "unity_scene_files", "audio_files",
            "animation_controller_and_clip_files",
        ):
            self.assertTrue(inventory[group])
            self.assertEqual(sum(inventory[group].values()), 0)

    def test_code_parity_remains_separate_from_asset_mirroring(self):
        code = self.manifest["unity_code_inventory"]
        self.assertEqual(code["runtime_csharp"], 86)
        self.assertEqual(code["editor_csharp"], 9)
        self.assertEqual(code["test_csharp"], 7)
        acceptance = code["runtime_and_editor_port_acceptance"]
        self.assertEqual(acceptance["accepted"], 1)
        self.assertEqual(acceptance["ported_pending_engine_verification"], 27)
        self.assertEqual(acceptance["partial"], 67)
        self.assertEqual(
            acceptance["accepted"] + acceptance["ported_pending_engine_verification"] +
            acceptance["partial"],
            acceptance["total_runtime_and_editor"],
        )


if __name__ == "__main__":
    unittest.main()
