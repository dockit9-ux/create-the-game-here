#!/usr/bin/env python3
"""Persist mobile LightmapGI import settings for static environment FBX sources.

This configures imported scene geometry for LightmapGI: meshes receive Static GI
mode and Godot generates a non-overlapping UV2 atlas on import. It deliberately
excludes skinned characters, animated actors, weapons, source Blender files and
collision-only FBX files. It prepares assets for editor baking; it does not claim
that LightmapGIData has already been baked or approved.
"""
from __future__ import annotations

import argparse
import math
import re
from pathlib import Path

LIGHT_BAKING = "meshes/light_baking"
LIGHTMAP_TEXEL_SIZE = "meshes/lightmap_texel_size"
STATIC_LIGHT_BAKING_VALUE = "1"  # ResourceImporterScene: Static Lightmaps.
ENVIRONMENT_TEXEL_SIZE = "0.40"
INTERIOR_TEXEL_SIZE = "0.18"


def parse_args() -> argparse.Namespace:
    default_project = Path(__file__).resolve().parents[1]
    parser = argparse.ArgumentParser()
    parser.add_argument("--project-root", type=Path, default=default_project)
    parser.add_argument(
        "--check",
        action="store_true",
        help="Verify sidecars already contain the required profile without changing them.",
    )
    return parser.parse_args()


def is_static_environment_asset(path: Path, project_root: Path) -> bool:
    relative = path.relative_to(project_root).as_posix().lower()
    name = path.stem.lower()
    excluded = (
        "/characters/",
        "/actors/",
        "/weapons/",
        "/source/",
        "/collision/",
    )
    if any(token in relative for token in excluded) or "collision" in name:
        return False

    return any(
        token in name
        for token in ("environment", "_chunk_", "terrain", "interior", "building", "architecture")
    )


def texel_size_for(path: Path) -> str:
    name = path.stem.lower()
    if any(token in name for token in ("interior", "building", "architecture")):
        return INTERIOR_TEXEL_SIZE
    return ENVIRONMENT_TEXEL_SIZE


def update_import_sidecar(sidecar: Path, texel_size: str, check_only: bool) -> bool:
    text = sidecar.read_text(encoding="utf-8")
    lines = text.splitlines()
    try:
        params_index = next(i for i, line in enumerate(lines) if line.strip() == "[params]")
    except StopIteration as exc:
        raise ValueError(f"Godot import sidecar has no [params] section: {sidecar}") from exc

    end_index = len(lines)
    for index in range(params_index + 1, len(lines)):
        if re.match(r"^\s*\[[^]]+\]\s*$", lines[index]):
            end_index = index
            break

    expected = {
        LIGHT_BAKING: STATIC_LIGHT_BAKING_VALUE,
        LIGHTMAP_TEXEL_SIZE: texel_size,
    }
    changed = False
    params_lines = lines[params_index + 1:end_index]

    for key, value in expected.items():
        pattern = re.compile(rf"^\s*{re.escape(key)}\s*=.*$")
        matches = [i for i, line in enumerate(params_lines) if pattern.match(line)]
        if matches:
            first = matches[0]
            replacement = f"{key}={value}"
            actual_value = params_lines[first].split("=", 1)[1].strip()
            equivalent = actual_value == value
            if key == LIGHTMAP_TEXEL_SIZE:
                try:
                    equivalent = math.isclose(
                        float(actual_value),
                        float(value),
                        rel_tol=0.0,
                        abs_tol=1e-7,
                    )
                except ValueError:
                    equivalent = False

            # Godot serializes floating-point importer values canonically (for
            # example 0.40 becomes 0.4). Compare numeric settings numerically so
            # --check verifies the actual value rather than its textual spelling.
            if not equivalent:
                if check_only:
                    raise ValueError(
                        f"{sidecar} has {actual_value!r}; expected numeric value {value!r}"
                    )
                params_lines[first] = replacement
                changed = True
            for duplicate in reversed(matches[1:]):
                if check_only:
                    raise ValueError(f"{sidecar} contains duplicate import option {key}")
                del params_lines[duplicate]
                changed = True
        else:
            if check_only:
                raise ValueError(f"{sidecar} is missing required import option {key}")
            params_lines.append(f"{key}={value}")
            changed = True

    if changed and not check_only:
        updated = lines[:params_index + 1] + params_lines + lines[end_index:]
        sidecar.write_text("\n".join(updated) + "\n", encoding="utf-8")
    return changed


def main() -> int:
    args = parse_args()
    project_root = args.project_root.resolve()
    art_root = project_root / "art"
    if not art_root.is_dir():
        raise SystemExit(f"Godot art folder is missing: {art_root}")

    assets = sorted(
        path for path in art_root.rglob("*.fbx")
        if is_static_environment_asset(path, project_root)
    )
    if not assets:
        raise SystemExit("No static environment FBX sources were found; refusing an empty lightmap profile.")

    changed = 0
    missing = []
    for asset in assets:
        sidecar = asset.with_name(asset.name + ".import")
        if not sidecar.is_file():
            missing.append(str(sidecar.relative_to(project_root)))
            continue
        if update_import_sidecar(sidecar, texel_size_for(asset), args.check):
            changed += 1

    if missing:
        raise SystemExit(
            "Godot has not generated import sidecars for these FBX assets; run the first editor import, "
            "then configure the lightmap profile:\n  " + "\n  ".join(missing[:30])
        )

    action = "verified" if args.check else "configured"
    print(
        f"LIGHTMAP_IMPORT_PROFILE={action}; static_environment_fbx={len(assets)}; "
        f"sidecars_changed={changed}; light_baking=StaticLightmaps; "
        f"environment_texel_size={ENVIRONMENT_TEXEL_SIZE}; "
        f"interior_texel_size={INTERIOR_TEXEL_SIZE}"
    )
    print("UV2 generation is enabled by Godot's Static Lightmaps importer option.")
    print("This is bake preparation only: no LightmapGIData bake or visual approval is claimed.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
