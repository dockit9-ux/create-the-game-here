#!/usr/bin/env python3
"""Validate and install additive Blender actor exports into the Godot-only art tree.

Unity source FBXs remain immutable. This synchronizer copies generated derivatives
from a temporary Blender batch into godot/art and updates only Godot transfer
metadata so the source/derivative relationship is explicit and hash-verifiable.
"""
from __future__ import annotations

import argparse
from collections import Counter
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import shutil
from typing import Any

EXPECTED_COUNTS = {
    "enemy": 10,
    "boss": 5,
    "npc": 13,
    "merchant": 5,
}
MINIMUM_ARTISTIC_DETAIL_COUNTS = {
    "enemy": 35, "boss": 48, "npc": 30, "merchant": 30,
}
FAMILY_DIRECTORIES = {
    "enemy": "enemies",
    "boss": "bosses",
    "npc": "npcs",
    "merchant": "merchants",
}
REQUIRED_FACIAL_BONES = {
    "Jaw", "Eye_L", "Eye_R", "Brow_L", "Brow_R", "Eyelid_L", "Eyelid_R"
}
REQUIRED_FACIAL_CLIPS = {
    "Facial_Blink", "Facial_Anger", "Facial_Surprise"
}
TRANSFER_PATH = Path("godot/metadata/GODOT_ASSET_TRANSFER.json")
OUTPUT_MANIFEST = Path("godot/art/EOTR_Godot_Actor_Expansion_Manifest.json")


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def git_blob_sha1(path: Path) -> str:
    data = path.read_bytes()
    digest = hashlib.sha1()
    digest.update(f"blob {len(data)}\0".encode("ascii"))
    digest.update(data)
    return digest.hexdigest()


def _write_json(path: Path, value: dict[str, Any]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(
        json.dumps(value, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )


def synchronize(root: Path, batch_dir: Path) -> dict[str, int]:
    root = root.resolve()
    batch_dir = batch_dir.resolve()
    source_manifest_path = batch_dir / "EOTR_Actor_Expansion_Manifest.json"
    if not source_manifest_path.is_file():
        raise FileNotFoundError(f"Blender actor manifest is missing: {source_manifest_path}")

    source_manifest = json.loads(source_manifest_path.read_text(encoding="utf-8"))
    actors = source_manifest.get("actors")
    if not isinstance(actors, list):
        raise ValueError("Blender actor manifest must contain an actors array.")

    counts = Counter(str(actor.get("family", "")) for actor in actors)
    if dict(counts) != EXPECTED_COUNTS:
        raise ValueError(f"Expected exactly {EXPECTED_COUNTS}, found {dict(counts)}.")
    if len(actors) != sum(EXPECTED_COUNTS.values()):
        raise ValueError(f"Expected 33 actor exports, found {len(actors)}.")

    installed: list[dict[str, Any]] = []
    installed_paths: set[str] = set()
    for actor in actors:
        family = str(actor.get("family", ""))
        if family not in FAMILY_DIRECTORIES:
            raise ValueError(f"Unsupported actor family: {family!r}")
        clips = set(actor.get("clips", []))
        facial_bones = set(actor.get("facial_bones", []))
        facial_clips = set(actor.get("facial_clips", []))
        if not REQUIRED_FACIAL_BONES.issubset(facial_bones):
            raise ValueError(
                f"{actor.get('id')}: facial bones missing "
                f"{sorted(REQUIRED_FACIAL_BONES - facial_bones)}"
            )
        if not REQUIRED_FACIAL_CLIPS.issubset(facial_clips) or not REQUIRED_FACIAL_CLIPS.issubset(clips):
            raise ValueError(
                f"{actor.get('id')}: facial clips missing "
                f"{sorted(REQUIRED_FACIAL_CLIPS - clips)}"
            )
        if family in {"npc", "merchant"} and "Talk" not in clips:
            raise ValueError(f"{actor.get('id')}: dialogue Talk animation is missing.")
        detail_count = int(actor.get("artistic_detail_count", 0))
        finish_version = int(actor.get("artistic_finish_version", 0))
        minimum_details = MINIMUM_ARTISTIC_DETAIL_COUNTS[family]
        if detail_count < minimum_details or finish_version < 2:
            raise ValueError(
                f"{actor.get('id')}: final costume/signature detail acceptance failed; "
                f"details={detail_count}/{minimum_details}; finishVersion={finish_version}."
            )

        batch_relative = Path(str(actor.get("path", "")))
        if batch_relative.is_absolute() or ".." in batch_relative.parts:
            raise ValueError(f"Unsafe actor batch path: {batch_relative}")
        source = batch_dir / batch_relative
        if not source.is_file() or source.stat().st_size < 4096:
            raise ValueError(f"Actor FBX is missing or implausibly small: {source}")
        expected_hash = str(actor.get("sha256", ""))
        actual_hash = sha256(source)
        if not expected_hash or actual_hash != expected_hash:
            raise ValueError(f"Actor FBX hash mismatch: {source}")

        destination_relative = (
            Path(FAMILY_DIRECTORIES[family]) / source.name
        )
        destination = root / "godot" / "art" / destination_relative
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, destination)
        if sha256(destination) != actual_hash:
            raise ValueError(f"Copied Godot actor hash mismatch: {destination}")

        godot_path = (Path("godot/art") / destination_relative).as_posix()
        if godot_path in installed_paths:
            raise ValueError(f"Duplicate Godot actor destination: {godot_path}")
        installed_paths.add(godot_path)

        record = dict(actor)
        record.update({
            "source_batch_path": batch_relative.as_posix(),
            "godot_path": godot_path,
            "godot_bytes": destination.stat().st_size,
            "godot_sha256": actual_hash,
            "godot_git_blob_sha1": git_blob_sha1(destination),
            "path": destination_relative.as_posix(),
        })
        installed.append(record)

    transfer_path = root / TRANSFER_PATH
    transfer = json.loads(transfer_path.read_text(encoding="utf-8"))

    # Production Blender runs create this separate editable source copy. Mirror
    # it into Godot when present; the small synthetic sync unit test intentionally
    # supplies only FBX fixtures and therefore has no .blend source to mirror.
    actor_source = root / "Tools/Blender/Generated/Source/EOTR_Actor_Expansion_Source.blend"
    godot_actor_source = root / "godot/art/source/EOTR_Actor_Expansion_Source.blend"
    blender_sources = transfer["verified_binary_assets"].get("blender_sources")
    if actor_source.is_file():
        if actor_source.stat().st_size < 1_000_000:
            raise ValueError(f"Additive actor Blender source copy is unexpectedly small: {actor_source}")
        if blender_sources is None:
            raise ValueError("The production Blender source-copy transfer ledger is missing.")
        godot_actor_source.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(actor_source, godot_actor_source)
        if sha256(godot_actor_source) != sha256(actor_source):
            raise ValueError("Godot actor Blender source mirror is not byte-identical to its authoring copy.")
        actor_source_record = next(
            (item for item in blender_sources["assets"]
             if item.get("unity_source_path") == "Tools/Blender/Generated/Source/EOTR_Actor_Expansion_Source.blend"),
            None,
        )
        if actor_source_record is None:
            raise ValueError("The actor Blender source copy is missing from the transfer ledger.")
        actor_source_record["bytes"] = actor_source.stat().st_size
        actor_source_record["git_blob_sha1"] = git_blob_sha1(actor_source)
        blender_sources["byte_identical_count"] = sum(
            1 for item in blender_sources["assets"]
            if git_blob_sha1(root / item["unity_source_path"]) ==
               git_blob_sha1(root / item["godot_path"])
        )
    elif blender_sources is not None:
        raise FileNotFoundError(
            f"Production additive actor Blender source copy is missing: {actor_source}"
        )

    fbx = transfer["verified_binary_assets"]["fbx"]
    transfer_assets = fbx.get("assets", [])
    by_path = {item.get("godot_path"): item for item in transfer_assets}
    if len(by_path) != len(transfer_assets):
        raise ValueError("Godot asset-transfer manifest contains duplicate paths.")

    for record in installed:
        item = by_path.get(record["godot_path"])
        if item is None:
            raise ValueError(
                f"Godot actor is absent from the asset-transfer ledger: {record['godot_path']}"
            )
        # Keep the Unity source byte count and blob hash as historical provenance.
        # Only the Godot derivative fields are refreshed.
        item["transfer_mode"] = "regenerated_godot_derivative"
        item["godot_bytes"] = record["godot_bytes"]
        item["godot_git_blob_sha1"] = record["godot_git_blob_sha1"]

    if len(installed_paths) != sum(EXPECTED_COUNTS.values()):
        raise ValueError("Not all 33 actor derivatives were installed.")
    fbx["byte_identical_count"] = sum(
        1 for item in transfer_assets if item.get("transfer_mode") == "byte_identical"
    )
    fbx["regenerated_derivative_count"] = sum(
        1 for item in transfer_assets
        if item.get("transfer_mode") == "regenerated_godot_derivative"
    )
    if fbx.get("godot_count") != len(transfer_assets):
        raise ValueError("Godot FBX transfer count does not match its ledger.")
    fbx["transfer_policy"] = (
        "Unity source FBX files are preserved byte-for-byte; 33 additive enemy, boss, "
        "NPC and merchant models are independently regenerated with facial rigs and "
        "expressions in Godot; hero forms and mobile terrain derivatives retain their "
        "own separately verified Godot transfer modes."
    )
    transfer["updated_at"] = datetime.now(timezone.utc).date().isoformat()

    output_manifest = {
        "project": "ECHOES OF THE RIFT",
        "pipeline": "Blender 5.2.5 -> facially rigged actors -> Godot 4.8 Android derivatives",
        "source_batch_manifest": "godot/art/EOTR_Actor_Expansion_Source_Manifest.json",
        "source_region_master": source_manifest.get("source_region_master", ""),
        "unity_actor_sources_modified": False,
        "original_blender_master_modified": False,
        "counts": dict(counts),
        "actor_count": len(installed),
        "required_facial_bones": sorted(REQUIRED_FACIAL_BONES),
        "required_facial_clips": sorted(REQUIRED_FACIAL_CLIPS),
        "actors": installed,
    }

    # Retain the exact source manifest in a compact audit copy without the
    # temporary filesystem-specific batch location.
    audit_source = dict(source_manifest)
    audit_source["actors"] = [
        {
            key: value for key, value in record.items()
            if key not in {"godot_bytes", "godot_sha256", "godot_git_blob_sha1"}
        }
        for record in installed
    ]
    _write_json(root / OUTPUT_MANIFEST, output_manifest)
    _write_json(root / Path("godot/art/EOTR_Actor_Expansion_Source_Manifest.json"), audit_source)
    _write_json(transfer_path, transfer)

    return {
        "actors": len(installed),
        "enemies": counts["enemy"],
        "bosses": counts["boss"],
        "npcs": counts["npc"],
        "merchants": counts["merchant"],
        "byte_identical_fbx": fbx["byte_identical_count"],
        "regenerated_derivative_fbx": fbx["regenerated_derivative_count"],
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", type=Path, default=Path.cwd())
    parser.add_argument("--batch-dir", type=Path, required=True)
    args = parser.parse_args()
    result = synchronize(args.root, args.batch_dir)
    print("EOTR_GODOT_ACTOR_SYNC_OK", json.dumps(result, sort_keys=True))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
