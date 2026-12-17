#!/usr/bin/env python3
"""Fail-closed audit of every preserved Unity C# source against its Godot destination.

A mapping means only that a plausible destination exists. It never means semantic
parity is accepted. Acceptance requires explicit evidence and a reviewed status.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MANIFEST_PATH = ROOT / "godot/metadata/unity_source_parity.json"
RELEASE_PATH = ROOT / "Documentation/GODOT_RELEASE_ACCEPTANCE.json"
ALLOWED_STATUSES = {"pending", "partial", "ported_pending_engine_verification", "accepted", "superseded"}


def fail(message: str) -> None:
    raise SystemExit(f"FAIL: {message}")


def require(condition: bool, message: str) -> None:
    if not condition:
        fail(message)
    print(f"PASS: {message}")


def load_json(path: Path) -> dict:
    if not path.is_file():
        fail(f"Required JSON file is missing: {path.relative_to(ROOT)}")
    try:
        value = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as error:
        fail(f"Could not read {path.relative_to(ROOT)}: {error}")
    if not isinstance(value, dict):
        fail(f"Expected a JSON object in {path.relative_to(ROOT)}")
    return value


def relative_files(folder: Path) -> set[str]:
    if not folder.is_dir():
        fail(f"Source directory is missing: {folder.relative_to(ROOT)}")
    return {
        path.relative_to(ROOT).as_posix()
        for path in folder.rglob("*.cs")
        if path.is_file()
    }


def audit_group(group: dict) -> tuple[int, int, int]:
    group_id = group.get("id")
    source_root = group.get("source_root")
    items = group.get("items")
    expected_count = group.get("expected_count")

    if not isinstance(group_id, str) or not isinstance(source_root, str):
        fail("Every source group needs string id and source_root fields.")
    if not isinstance(items, list) or not isinstance(expected_count, int):
        fail(f"{group_id}: items and expected_count are required.")

    actual = relative_files(ROOT / source_root)
    listed: list[str] = []
    for item in items:
        if not isinstance(item, dict):
            fail(f"{group_id}: every item must be an object.")
        source = item.get("source")
        status = item.get("status")
        targets = item.get("godot_targets")
        next_action = item.get("next_action")
        note = item.get("parity_note")

        if not isinstance(source, str) or not source.startswith(source_root + "/"):
            fail(f"{group_id}: invalid source path: {source!r}")
        if status not in ALLOWED_STATUSES:
            fail(f"{source}: invalid status {status!r}")
        if not isinstance(targets, list) or not all(isinstance(p, str) for p in targets):
            fail(f"{source}: godot_targets must be a list of repository-relative paths.")
        if not isinstance(next_action, str) or not next_action.strip():
            fail(f"{source}: next_action is mandatory; no silent skips.")
        if not isinstance(note, str) or not note.strip():
            fail(f"{source}: parity_note is mandatory.")

        listed.append(source)
        if not (ROOT / source).is_file():
            fail(f"{source}: source file is missing from the preserved Unity tree.")

        if status in {"partial", "ported_pending_engine_verification", "accepted", "superseded"} and not targets:
            fail(f"{source}: {status} requires at least one concrete Godot target.")
        if status == "pending" and targets:
            fail(f"{source}: pending items must not pretend to have a mapped destination.")

        for target in targets:
            target_path = ROOT / target
            if not target_path.is_file():
                fail(f"{source}: mapped target does not exist: {target}")

        if status in {"accepted", "superseded", "ported_pending_engine_verification"}:
            evidence = item.get("evidence")
            if not isinstance(evidence, list) or not evidence or not all(
                isinstance(entry, str) and entry.strip() for entry in evidence
            ):
                fail(f"{source}: accepted/superseded requires traceable evidence.")

    duplicates = sorted({p for p in listed if listed.count(p) > 1})
    if duplicates:
        fail(f"{group_id}: duplicate manifest entries: {duplicates}")

    declared = set(listed)
    missing = sorted(actual - declared)
    stale = sorted(declared - actual)
    if missing or stale:
        fail(
            f"{group_id}: inventory mismatch. Unlisted={missing}; "
            f"not present in source tree={stale}"
        )
    if len(listed) != expected_count:
        fail(
            f"{group_id}: expected_count={expected_count}, "
            f"but manifest contains {len(listed)} unique files."
        )

    accepted = sum(item["status"] in {"accepted", "superseded"} for item in items)
    ported_pending = sum(item["status"] == "ported_pending_engine_verification" for item in items)
    partial = sum(item["status"] == "partial" for item in items)
    pending = sum(item["status"] == "pending" for item in items)
    print(
        f"PASS: {group_id}: {len(listed)} source files inventoried "
        f"({accepted} accepted, {ported_pending} ported awaiting engine verification, "
        f"{partial} partial, {pending} pending)."
    )
    return len(listed), accepted, pending + partial + ported_pending


def audit_supplemental(manifest: dict) -> None:
    for item in manifest.get("supplemental_sources", []):
        source = item.get("source")
        status = item.get("status")
        targets = item.get("godot_targets", [])
        next_action = item.get("next_action")
        path = ROOT / source if isinstance(source, str) else None
        if path is None or not path.exists():
            fail(f"Supplemental source is missing: {source!r}")
        if status not in ALLOWED_STATUSES:
            fail(f"{source}: invalid supplemental status {status!r}")
        if not isinstance(targets, list) or not targets:
            fail(f"{source}: supplemental source must have concrete mapped targets.")
        if not isinstance(next_action, str) or not next_action.strip():
            fail(f"{source}: supplemental source needs a next_action.")
        for target in targets:
            if not (ROOT / target).exists():
                fail(f"{source}: supplemental target does not exist: {target}")
    print("PASS: supplemental Unity input and Blender sources are tracked.")


def audit_release_lock(runtime_open: bool, editor_open: bool, tests_open: bool) -> None:
    release = load_json(RELEASE_PATH)
    gates = release.get("gates")
    if not isinstance(gates, dict):
        fail("Release acceptance manifest has no gates object.")

    runtime_gate = gates.get("unity_runtime_source_parity", {})
    editor_gate = gates.get("unity_editor_tool_parity", {})
    tests_gate = gates.get("unity_test_source_parity", {})
    if runtime_open and runtime_gate.get("passed") is True:
        fail("Runtime parity gate cannot pass while any source file is partial or pending.")
    if editor_open and editor_gate.get("passed") is True:
        fail("Editor parity gate cannot pass while any tool is partial or pending.")
    if tests_open and tests_gate.get("passed") is True:
        fail("Unity test parity gate cannot pass while any original test file is partial or pending.")
    all_gates_passed = all(
        isinstance(gate, dict) and gate.get("passed") is True
        for gate in gates.values()
    )
    if release.get("release_ready") is True and not all_gates_passed:
        fail("release_ready cannot be true while any acceptance gate is incomplete.")
    if not all_gates_passed:
        require(
            release.get("release_ready") is False,
            "final APK/release remains locked while acceptance gates are incomplete"
        )
    else:
        print("PASS: all release manifest gates report accepted.")


def main() -> int:
    manifest = load_json(MANIFEST_PATH)
    groups = manifest.get("source_groups")
    counts = manifest.get("counts")
    if not isinstance(groups, list) or not isinstance(counts, dict):
        fail("Manifest must contain source_groups and counts.")

    totals = {"unity_runtime": (0, 0, 0), "unity_editor": (0, 0, 0), "unity_tests": (0, 0, 0)}
    for group in groups:
        result = audit_group(group)
        totals[group["id"]] = result

    runtime_count, runtime_accepted, runtime_open_count = totals.get("unity_runtime", (0, 0, 0))
    editor_count, editor_accepted, editor_open_count = totals.get("unity_editor", (0, 0, 0))
    require(
        counts.get("unity_runtime_cs") == runtime_count,
        "manifest runtime count matches the live Unity source tree"
    )
    require(
        counts.get("unity_editor_cs") == editor_count,
        "manifest editor count matches the live Unity source tree"
    )
    tests_count, tests_accepted, tests_open_count = totals.get("unity_tests", (0, 0, 0))
    require(
        counts.get("unity_tests_cs") == tests_count,
        "manifest Unity test count matches the live Unity test source tree"
    )

    audit_supplemental(manifest)
    audit_release_lock(
        runtime_open=runtime_accepted != runtime_count or runtime_open_count > 0,
        editor_open=editor_accepted != editor_count or editor_open_count > 0,
        tests_open=tests_accepted != tests_count or tests_open_count > 0,
    )

    print(
        "SOURCE PARITY SUMMARY: "
        f"runtime {runtime_accepted}/{runtime_count} accepted; "
        f"editor {editor_accepted}/{editor_count} accepted; "
        f"Unity tests {tests_accepted}/{tests_count} accepted."
    )
    print("A mapped or existing Godot file is not semantic parity acceptance.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
