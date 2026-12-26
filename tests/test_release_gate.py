import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "godot" / "tools"))

from validate_release_gate import REQUIRED_GATES, REQUIRED_PRIORITY_GROUPS, evaluate_document


def valid_manifest():
    return {
        "schema_version": 1,
        "release_ready": True,
        "production_priority_order": [
            {
                "id": group_id,
                "title_en": f"Priority {index}",
                "title_ar": f"الأولوية {index}",
                "gates": list(gates),
                "acceptance_criteria": ["verified evidence"],
            }
            for index, (group_id, gates) in enumerate(REQUIRED_PRIORITY_GROUPS, start=1)
        ],
        "gates": {
            name: {"passed": True, "evidence": [f"evidence/{name}.md"]}
            for name in REQUIRED_GATES
        },
    }


class ReleaseGateTests(unittest.TestCase):
    def test_every_required_gate_needs_explicit_evidence(self):
        self.assertEqual(evaluate_document(valid_manifest()), [])

    def test_checked_in_manifest_preserves_all_nine_priorities_and_keeps_real_lightmap_bake_closed(self):
        manifest = json.loads(
            (ROOT / "Documentation" / "GODOT_RELEASE_ACCEPTANCE.json").read_text(encoding="utf-8")
        )
        self.assertFalse(manifest["release_ready"])
        self.assertEqual(len(manifest["gates"]), len(REQUIRED_GATES))
        self.assertEqual(
            [item["id"] for item in manifest["production_priority_order"]],
            [item[0] for item in REQUIRED_PRIORITY_GROUPS],
        )
        self.assertEqual(
            manifest["production_priority_order"][1]["gates"],
            [
                "five_region_lightmap_bakes_and_reflections",
                "rendering_and_performance_acceptance",
            ],
        )
        lightmap_gate = manifest["gates"]["five_region_lightmap_bakes_and_reflections"]
        self.assertIs(lightmap_gate["passed"], False)
        self.assertEqual(lightmap_gate["evidence"], [])
        blockers = evaluate_document(manifest)
        self.assertTrue(any("release_ready" in item for item in blockers))
        self.assertTrue(any("five_region_lightmap_bakes_and_reflections" in item for item in blockers))

    def test_incomplete_project_is_blocked(self):
        document = valid_manifest()
        document["release_ready"] = False
        document["gates"]["five_complete_regions_and_world_streaming"]["passed"] = False
        document["gates"]["five_complete_regions_and_world_streaming"]["evidence"] = []
        blockers = evaluate_document(document)
        self.assertTrue(any("release_ready" in item for item in blockers))
        self.assertTrue(any("five_complete_regions_and_world_streaming" in item for item in blockers))

    def test_priority_list_must_contain_all_nine_items_in_exact_order(self):
        document = valid_manifest()
        document["production_priority_order"].pop()
        blockers = evaluate_document(document)
        self.assertTrue(any("production_priority_order" in item for item in blockers))

    def test_priority_items_cannot_be_reordered(self):
        document = valid_manifest()
        items = document["production_priority_order"]
        items[0], items[1] = items[1], items[0]
        blockers = evaluate_document(document)
        self.assertTrue(any("exact order" in item for item in blockers))

    def test_priority_gates_must_cover_every_release_gate_exactly_once(self):
        document = valid_manifest()
        document["production_priority_order"][0]["gates"].append("complete_audio_and_vfx")
        blockers = evaluate_document(document)
        self.assertTrue(any("gate mapping" in item or "coverage mismatch" in item for item in blockers))

    def test_actual_five_region_lightmap_bake_is_an_independent_release_gate(self):
        document = valid_manifest()
        document["gates"]["five_region_lightmap_bakes_and_reflections"]["passed"] = False
        document["gates"]["five_region_lightmap_bakes_and_reflections"]["evidence"] = []
        blockers = evaluate_document(document)
        self.assertTrue(any("five_region_lightmap_bakes_and_reflections" in item for item in blockers))

    def test_campaign_story_and_final_boss_are_an_independent_release_gate(self):
        document = valid_manifest()
        document["gates"]["complete_branching_campaign_and_final_boss"]["passed"] = False
        document["gates"]["complete_branching_campaign_and_final_boss"]["evidence"] = []
        blockers = evaluate_document(document)
        self.assertTrue(any("complete_branching_campaign_and_final_boss" in item for item in blockers))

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
