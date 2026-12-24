#!/usr/bin/env python3
"""Mirror the additive actor Blender authoring copy into Godot's art source tree."""
from __future__ import annotations

import hashlib
import json
from pathlib import Path
import shutil
from datetime import datetime, timezone


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def git_blob_sha1(path: Path) -> str:
    data = path.read_bytes()
    return hashlib.sha1(f"blob {len(data)}\0".encode("ascii") + data).hexdigest()


def mirror(root: Path) -> dict[str, int | str]:
    root = root.resolve()
    source = root / "Tools/Blender/Generated/Source/EOTR_Actor_Expansion_Source.blend"
    destination = root / "godot/art/source/EOTR_Actor_Expansion_Source.blend"
    ledger_path = root / "godot/metadata/GODOT_ASSET_TRANSFER.json"

    if not source.is_file() or source.stat().st_size < 1_000_000:
        raise FileNotFoundError(f"Additive actor Blender source copy missing or too small: {source}")

    ledger = json.loads(ledger_path.read_text(encoding="utf-8"))
    section = ledger["verified_binary_assets"]["blender_sources"]
    record = next(
        (item for item in section["assets"]
         if item.get("unity_source_path") ==
         "Tools/Blender/Generated/Source/EOTR_Actor_Expansion_Source.blend"),
        None,
    )
    if record is None:
        raise ValueError("Actor Blender source copy is missing from the transfer ledger.")

    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, destination)
    source_hash = sha256(source)
    destination_hash = sha256(destination)
    if source_hash != destination_hash:
        raise ValueError("Godot mirror hash differs from the Blender actor authoring copy.")

    source_blob = git_blob_sha1(source)
    destination_blob = git_blob_sha1(destination)
    if source_blob != destination_blob:
        raise ValueError("Godot mirror Git blob differs from the Blender actor source.")

    record["bytes"] = source.stat().st_size
    record["git_blob_sha1"] = source_blob
    section["byte_identical_count"] = sum(
        1 for item in section["assets"]
        if git_blob_sha1(root / item["unity_source_path"]) ==
           git_blob_sha1(root / item["godot_path"])
    )
    if section["byte_identical_count"] != len(section["assets"]):
        raise ValueError("Not all Blender source scene mirrors are byte-identical.")

    ledger["updated_at"] = datetime.now(timezone.utc).date().isoformat()
    ledger_path.write_text(
        json.dumps(ledger, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
    return {
        "bytes": source.stat().st_size,
        "sha256": source_hash,
        "git_blob_sha1": source_blob,
        "byte_identical_blender_sources": section["byte_identical_count"],
    }


if __name__ == "__main__":
    result = mirror(Path.cwd())
    print("EOTR_ACTOR_SOURCE_MIRROR_OK", json.dumps(result, sort_keys=True))
