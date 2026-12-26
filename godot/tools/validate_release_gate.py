#!/usr/bin/env python3
"""Fail-closed release gate for ECHOES OF THE RIFT.

This script deliberately blocks Android packaging until the full game—not merely
its source tree or a smoke-test APK—has passed every documented acceptance gate.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parents[2]
MANIFEST_PATH = ROOT / "Documentation" / "GODOT_RELEASE_ACCEPTANCE.json"

REQUIRED_GATES = (
    "unity_runtime_source_parity",
    "unity_editor_tool_parity",
    "unity_test_source_parity",
    "original_blender_and_asset_integrity",
    "lightmap_gi_bake_and_visual_acceptance",
    "complete_hero_and_character_art",
    "five_complete_regions_and_world_streaming",
    "animation_and_cinematics",
    "combat_ai_bosses_and_abilities",
    "rpg_progression_quests_and_interactions",
    "complete_audio_and_vfx",
    "arabic_english_localization",
    "offline_save_and_unity_migration",
    "mobile_controls_and_accessibility",
    "rendering_and_performance_acceptance",
    "full_playthrough_and_regression_qa",
    "android_device_acceptance",
    "final_release_security_and_packaging",
)


def evaluate_document(document: Any) -> list[str]:
    """Return every release blocker; an absent or malformed gate always fails."""
    blockers: list[str] = []
    if not isinstance(document, dict):
        return ["release manifest must be a JSON object"]

    if document.get("schema_version") != 1:
        blockers.append("schema_version must be 1")
    if document.get("release_ready") is not True:
        blockers.append("release_ready must be explicitly true")

    gates = document.get("gates")
    if not isinstance(gates, dict):
        return blockers + ["gates must be a JSON object"]

    for gate_name in REQUIRED_GATES:
        gate = gates.get(gate_name)
        if not isinstance(gate, dict):
            blockers.append(f"{gate_name}: gate record is missing or invalid")
            continue
        if gate.get("passed") is not True:
            blockers.append(f"{gate_name}: acceptance has not passed")
        evidence = gate.get("evidence")
        if not isinstance(evidence, list) or not evidence or not all(
            isinstance(item, str) and item.strip() for item in evidence
        ):
            blockers.append(f"{gate_name}: traceable evidence is required")

    unexpected = sorted(set(gates) - set(REQUIRED_GATES))
    if unexpected:
        blockers.append("unknown gate names: " + ", ".join(unexpected))

    return blockers


def main() -> int:
    try:
        document = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
    except FileNotFoundError:
        print(f"BLOCKED: required release manifest is missing: {MANIFEST_PATH}")
        return 2
    except (OSError, json.JSONDecodeError) as exc:
        print(f"BLOCKED: release manifest cannot be read: {exc}")
        return 2

    blockers = evaluate_document(document)
    if blockers:
        print("ANDROID EXPORT LOCKED: the full game has not passed final acceptance.")
        for blocker in blockers:
            print(f" - {blocker}")
        print(f"\n{len(blockers)} release blocker(s) remain. No APK may be exported.")
        return 1

    print("All full-game release gates passed with evidence. Android export may proceed.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
