from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


def test_original_npc_portrait_camera_is_oriented_before_the_detached_viewport_enters_tree():
    source = (ROOT / "godot/Scripts/World/NpcDialogueController.cs").read_text(encoding="utf-8")
    portrait_start = source.index("private Control? BuildOriginalNpcPortrait(")
    portrait_end = source.index("private Button MakeButton(", portrait_start)
    portrait = source[portrait_start:portrait_end]
    assert "camera.LookAtFromPosition(" in portrait
    assert "camera.LookAt(" not in portrait
    assert "stage.AddChild(camera);" in portrait
    assert "Node not inside tree" not in portrait
