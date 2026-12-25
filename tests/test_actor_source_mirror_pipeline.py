import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_actor_source_mirror_copies_exact_blender_file_and_updates_all_three_scene_provenance():
    script = read("Tools/Blender/mirror_actor_source_to_godot.py")
    workflow = read(".github/workflows/godot-actor-source-mirror.yml")
    ledger_path = ROOT / "godot/metadata/GODOT_ASSET_TRANSFER.json"
    ledger = json.loads(ledger_path.read_text(encoding="utf-8"))
    sources = ledger["verified_binary_assets"]["blender_sources"]
    actor = next(
        item for item in sources["assets"]
        if item["unity_source_path"].endswith("EOTR_Actor_Expansion_Source.blend")
    )
    original = ROOT / actor["unity_source_path"]
    mirror = ROOT / actor["godot_path"]

    assert original.is_file() and mirror.is_file()
    assert original.stat().st_size == actor["bytes"]
    assert mirror.stat().st_size == actor["bytes"]
    assert hashlib.sha256(original.read_bytes()).hexdigest() == hashlib.sha256(mirror.read_bytes()).hexdigest()
    assert sources["unity_count"] == sources["godot_count"] == 3
    assert sources["byte_identical_count"] == 3

    assert "shutil.copy2(source, destination)" in script
    assert "source_hash != destination_hash" in script
    assert "source_blob != destination_blob" in script
    assert "git_blob_sha1" in script
    assert "godot/art/source/EOTR_Actor_Expansion_Source.blend" in workflow
    assert "git rebase" in workflow
    assert "git push --force" not in workflow


def test_actor_facial_generator_remains_separate_from_immutable_original_blender_tool():
    original = read("Tools/Blender/generate_actor_expansions.py")
    enhanced = read("Tools/Blender/generate_actor_expansions_aaa.py")
    sync = read("Tools/Blender/sync_godot_actor_expansions.py")
    workflow = read(".github/workflows/blender-actor-expansion.yml")

    assert "def add_actor_facial_rig" not in original
    assert "def add_actor_facial_rig" in enhanced
    assert '"Facial_Blink"' in enhanced
    assert '"Facial_Anger"' in enhanced
    assert '"Facial_Surprise"' in enhanced
    assert "add_actor_facial_actions(rig)" in enhanced
    assert "33" in sync
    assert "generate_actor_expansions_aaa.py" in workflow
    assert "godot/art/source/EOTR_Actor_Expansion_Source.blend" in workflow
