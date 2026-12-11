import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LEGACY_INPUT_API = re.compile(
    r"\b(?:UnityEngine\.)?Input\.(?:GetAxis(?:Raw)?|GetButton(?:Down|Up)?|"
    r"GetKey(?:Down|Up)?|GetMouseButton(?:Down|Up)?|GetTouch|GetJoystickNames|"
    r"touches|mousePosition|acceleration|anyKey(?:Down)?|inputString|multiTouchEnabled)\b"
)


class MobileInputProjectSetupTests(unittest.TestCase):
    def test_input_system_package_and_assembly_reference_are_pinned(self):
        manifest = json.loads((ROOT / "Packages/manifest.json").read_text(encoding="utf-8"))
        self.assertEqual(manifest["dependencies"].get("com.unity.inputsystem"), "1.20.2")

        assembly = json.loads(
            (ROOT / "Assets/EchoesOfTheRift/Runtime/EchoesOfTheRift.Runtime.asmdef")
            .read_text(encoding="utf-8")
        )
        self.assertIn("Unity.InputSystem", assembly.get("references", []))

    def test_editor_bootstrap_targets_global_and_active_profile_settings(self):
        source = (
            ROOT / "Assets/EchoesOfTheRift/Editor/MobileInputProjectSetup.cs"
        ).read_text(encoding="utf-8")

        self.assertIn("[InitializeOnLoad]", source)
        self.assertIn("EditorApplication.delayCall += ConfigureAfterEditorLoad", source)
        self.assertIn('"activeInputHandler"', source)
        self.assertIn("InputSystemOnly = 1", source)
        self.assertIn('"s_GlobalPlayerSettings"', source)
        self.assertIn('"m_PlayerSettings"', source)
        self.assertIn("BuildProfile.GetActiveBuildProfile()", source)
        self.assertIn("serializedSettings.ApplyModifiedProperties()", source)
        self.assertIn("ValidateActiveInputHandler()", source)

    def test_cloud_and_local_android_builds_enforce_new_input_handling(self):
        cloud = (ROOT / "Assets/Editor/CloudBuildPreExport.cs").read_text(encoding="utf-8")
        local = (
            ROOT / "Assets/EchoesOfTheRift/Editor/UnityAndroidBuild.cs"
        ).read_text(encoding="utf-8")

        for source in (cloud, local):
            self.assertIn("MobileInputProjectSetup.EnsureConfigured()", source)
            self.assertIn("MobileInputProjectSetup.ValidateActiveInputHandler()", source)

    def test_performance_overlay_uses_new_input_system_for_editor_toggle(self):
        source = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("using UnityEngine.InputSystem;", source)
        self.assertIn("Keyboard.current.f3Key.wasPressedThisFrame", source)
        self.assertNotIn("Input.GetKeyDown", source)

    def test_runtime_code_does_not_use_legacy_input_manager_apis(self):
        runtime = ROOT / "Assets/EchoesOfTheRift/Runtime"
        offenders = []
        for source in runtime.rglob("*.cs"):
            content = source.read_text(encoding="utf-8")
            if LEGACY_INPUT_API.search(content):
                offenders.append(str(source.relative_to(ROOT)))
        self.assertEqual(offenders, [], "Legacy Input Manager APIs found: " + ", ".join(offenders))


if __name__ == "__main__":
    unittest.main()
