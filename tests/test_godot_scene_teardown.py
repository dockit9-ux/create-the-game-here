from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GODOT = ROOT / "godot"


def read(relative: str) -> str:
    return (GODOT / relative).read_text(encoding="utf-8")


def test_imported_fbx_rigs_are_released_as_one_deferred_scene_tree_unit():
    actor = read("Scripts/Actors/OriginalActorVisual.cs")
    release = actor.split("public void ReleaseImportedScene()", 1)[1].split(
        "private static string CanonicalClipName", 1
    )[0]
    assert "_animationPlayer.Stop();" in release
    assert "_animationPlayer.Stop();" in release
    assert "_importedRoot.ProcessMode = ProcessModeEnum.Disabled;" in release
    assert "_importedRoot.QueueFree();" not in release
    assert "importedNode.Free();" not in release
    assert "importedRoot.Free();" not in release


def test_gameplay_acceptance_teardown_never_frees_imported_scene_children_manually():
    runner = read("Scripts/Tests/TestRunner.cs")
    helper = runner.split("private static void QueueNodeTreeFree", 1)[1].split(
        "private static void ReleaseImportedActorResources", 1
    )[0]
    assert "root.QueueFree();" in helper
    assert "node.Free();" not in helper
    assert "artRoot.QueueFree();" in runner
    assert "FreeNodeTreeImmediately" not in runner
