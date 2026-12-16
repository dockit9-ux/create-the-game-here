import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "godot" / "tools"))

from validate_release_gate import REQUIRED_GATES, evaluate_document


def valid_manifest():
    return {
        "schema_version": 1,
        "release_ready": True,
        "gates": {
            name: {"passed": True, "evidence": [f"evidence/{name}.md"]}
            for name in REQUIRED_GATES
        },
    }


class ReleaseGateTests(unittest.TestCase):
    def test_every_required_gate_needs_explicit_evidence(self):
        self.assertEqual(evaluate_document(valid_manifest()), [])

    def test_incomplete_project_is_blocked(self):
        document = valid_manifest()
        document["release_ready"] = False
        document["gates"]["five_complete_regions_and_world_streaming"]["passed"] = False
        document["gates"]["five_complete_regions_and_world_streaming"]["evidence"] = []
        blockers = evaluate_document(document)
        self.assertTrue(any("release_ready" in item for item in blockers))
        self.assertTrue(any("five_complete_regions_and_world_streaming" in item for item in blockers))

    def test_missing_gate_fails_closed(self):
        document = valid_manifest()
        del document["gates"]["complete_audio_and_vfx"]
        blockers = evaluate_document(document)
        self.assertTrue(any("complete_audio_and_vfx" in item for item in blockers))

    def test_evidence_cannot_be_empty_or_blank(self):
        document = valid_manifest()
        document["gates"]["android_device_acceptance"]["evidence"] = ["  "]
        blockers = evaluate_document(document)
        self.assertTrue(any("android_device_acceptance" in item for item in blockers))

    def test_unknown_gate_is_rejected_to_prevent_typo_based_bypass(self):
        document = valid_manifest()
        document["gates"]["android_device_acceptence"] = {"passed": True, "evidence": ["x"]}
        blockers = evaluate_document(document)
        self.assertTrue(any("unknown gate names" in item for item in blockers))


if __name__ == "__main__":
    unittest.main()
