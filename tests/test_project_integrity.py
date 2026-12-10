import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class ProjectIntegrityTests(unittest.TestCase):
    def test_manifest_is_valid_and_pinned(self):
        manifest = json.loads((ROOT / "Packages/manifest.json").read_text(encoding="utf-8"))
        self.assertEqual(manifest["dependencies"]["com.unity.render-pipelines.universal"], "17.3.0")
        self.assertEqual(manifest["dependencies"]["com.unity.inputsystem"], "1.20.2")

    def test_editor_assembly_is_editor_only(self):
        asmdef = json.loads(
            (ROOT / "Assets/EchoesOfTheRift/Editor/EchoesOfTheRift.Editor.asmdef").read_text(
                encoding="utf-8"
            )
        )
        self.assertEqual(asmdef["includePlatforms"], ["Editor"])

    def test_runtime_has_no_editor_namespace_reference(self):
        for source in (ROOT / "Assets/EchoesOfTheRift/Runtime").rglob("*.cs"):
            self.assertNotIn("using UnityEditor", source.read_text(encoding="utf-8"))

    def test_input_actions_are_present(self):
        actions = json.loads(
            (ROOT / "Assets/EchoesOfTheRift/Input/PlayerControls.inputactions").read_text(
                encoding="utf-8"
            )
        )
        gameplay = next(item for item in actions["maps"] if item["name"] == "Gameplay")
        names = {item["name"] for item in gameplay["actions"]}
        self.assertTrue({"Move", "Look", "Jump", "Sprint"}.issubset(names))


if __name__ == "__main__":
    unittest.main()
