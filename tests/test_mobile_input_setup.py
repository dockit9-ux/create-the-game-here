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

    def test_builtin_engine_modules_used_by_gameplay_are_pinned(self):
        manifest = json.loads((ROOT / "Packages/manifest.json").read_text(encoding="utf-8"))
        dependencies = manifest["dependencies"]
        for package in (
            "com.unity.modules.animation",
            "com.unity.modules.audio",
            "com.unity.modules.particlesystem",
        ):
            self.assertEqual(dependencies.get(package), "1.0.0", package)

    def test_diagnostics_namespace_is_imported_by_all_overlay_callers(self):
        callers = (
            "Assets/EchoesOfTheRift/Runtime/Shops/PlayerEquipmentShopController.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/QuestJournalOverlay.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/PlayerInventoryOverlay.cs",
        )
        for relative_path in callers:
            source = (ROOT / relative_path).read_text(encoding="utf-8")
            self.assertIn("using EchoesOfTheRift.Diagnostics;", source, relative_path)
            self.assertIn("PerformanceDiagnosticsOverlay", source, relative_path)

    def test_player_equipment_public_catalogue_members_are_unique(self):
        source = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerEquipment.cs"
        ).read_text(encoding="utf-8")
        for declaration in (
            "public WeaponDefinition[] WeaponCatalogue",
            "public ArmourDefinition[] ArmourCatalogue",
            "public int GetWeaponUpgradeLevelFor(string id)",
            "public int GetArmourUpgradeLevelFor(string id)",
        ):
            self.assertEqual(source.count(declaration), 1, declaration)

    def test_mobile_touch_router_imports_touch_control_namespace(self):
        source = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("using UnityEngine.InputSystem.Controls;", source)
        self.assertIn("private void ProcessTouch(TouchControl touch)", source)

    def test_boss_attack_random_selection_uses_unity_engine_random(self):
        source = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("UnityEngine.Random.Range(0, attacks.Length)", source)
        self.assertNotIn("int start = Random.Range(", source)

    def test_world_discovery_imports_quest_signal_bus_namespace(self):
        source = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldMapDiscoveryTrigger.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("using EchoesOfTheRift.Quests;", source)
        self.assertIn("QuestSignalBus.Publish(", source)

    def test_treasure_cache_imports_game_locale_namespace(self):
        source = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/World/TreasureCache.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("using EchoesOfTheRift.Localization;", source)
        self.assertIn("GameLocale.Text(", source)

    def test_runtime_code_does_not_use_legacy_input_manager_apis(self):
        runtime = ROOT / "Assets/EchoesOfTheRift/Runtime"
        offenders = []
        for source in runtime.rglob("*.cs"):
            content = source.read_text(encoding="utf-8")
            if LEGACY_INPUT_API.search(content):
                offenders.append(str(source.relative_to(ROOT)))
        self.assertEqual(offenders, [], "Legacy Input Manager APIs found: " + ", ".join(offenders))


    def test_android_gamepad_bindings_cover_movement_combat_and_camera(self):
        project = (ROOT / "godot/project.godot").read_text(encoding="utf-8")
        player = (ROOT / "godot/Scripts/Actors/PlayerCharacter.cs").read_text(encoding="utf-8")
        target = (ROOT / "godot/Scripts/Systems/TargetLockController.cs").read_text(encoding="utf-8")
        for action in (
            "move_left", "move_right", "move_forward", "move_back",
            "jump", "sprint", "attack_light", "attack_heavy", "dodge",
            "block", "interact", "transform", "ability_primary",
            "ability_secondary", "ability_cycle", "lock_on",
        ):
            block = project.split(action + "={", 1)[1].split("}", 1)[0]
            self.assertIn("InputEventJoypad", block)
        self.assertIn("JoyAxis.RightX", player)
        self.assertIn("JoyAxis.RightY", player)
        self.assertIn("ApplyGamepadDeadZone", player)
        self.assertIn("Input.StartJoyVibration", player)
        self.assertIn("FindAimAssistTarget", target)
        self.assertIn("InvertCameraY", player)

    def test_mobile_touch_router_applies_saved_haptics_and_safe_area_controls(self):
        source = (ROOT / "godot/Scripts/UI/MobileControls.cs").read_text(encoding="utf-8")
        self.assertIn("DisplayServer.GetDisplaySafeArea()", source)
        self.assertIn("TriggerHapticFeedback", source)
        self.assertIn("HudOpacity", source)

if __name__ == "__main__":
    unittest.main()
