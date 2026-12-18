import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class MobileGraphicsSettingsTests(unittest.TestCase):
    def test_graphics_preferences_are_saved_in_schema_eight(self):
        data = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/GameSaveData.cs").read_text(encoding="utf-8")
        service = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/SaveService.cs").read_text(encoding="utf-8")
        self.assertIn("schemaVersion = 8", data)
        self.assertIn("CurrentSchemaVersion = 8", service)
        for field in (
            "renderScale", "textureMipmapLimit", "shadowsEnabled", "shadowQuality",
            "shadowDistance", "lodDetailScale", "softParticles"
        ):
            self.assertIn(field, data)
            self.assertIn("loaded." + field, service)

    def test_v7_migration_preserves_existing_world_state_and_initializes_graphics(self):
        service = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/SaveService.cs").read_text(encoding="utf-8")
        world_state_migration = service.index("if (loaded.schemaVersion == 6)")
        graphics_migration = service.index("if (loaded.schemaVersion == 7)")
        self.assertLess(world_state_migration, graphics_migration)
        migration = service[graphics_migration:service.index("if (loaded.inventoryItemIds", graphics_migration)]
        self.assertIn("loaded.renderScale = 0.9f", migration)
        self.assertIn("loaded.textureMipmapLimit = 1", migration)
        self.assertIn("loaded.schemaVersion = CurrentSchemaVersion", migration)

    def test_runtime_exposes_and_clamps_display_settings(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs").read_text(encoding="utf-8")
        for method in (
            "SetRenderScale", "SetTextureMipmapLimit", "SetShadowsEnabled",
            "SetShadowQuality", "SetShadowDistance", "SetLodDetailScale", "SetSoftParticles"
        ):
            self.assertIn("void " + method, source)
        self.assertIn("Mathf.Clamp(value, 0.65f, 1f)", source)
        self.assertIn("Mathf.Clamp(value, 12f, 55f)", source)
        self.assertIn("Mathf.Clamp(value, 0.5f, 1.5f)", source)

    def test_settings_apply_to_urp_and_unity_quality_settings(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs").read_text(encoding="utf-8")
        self.assertIn("QualitySettings.globalTextureMipmapLimit = textureMipmapLimit", source)
        self.assertIn("QualitySettings.softParticles = softParticles", source)
        self.assertIn("QualitySettings.shadows =", source)
        self.assertIn("QualitySettings.shadowDistance = shadowsEnabled ? shadowDistance : 0f", source)
        self.assertIn("activeUrp.renderScale = renderScale", source)
        self.assertIn("QualitySettings.lodBias = presetLodBias * lodDetailScale", source)

    def test_android_mobile_renderer_uses_hysteretic_dynamic_resolution_scaling(self):
        profile = (ROOT / "godot/Scripts/Systems/MobilePerformanceProfile.cs").read_text(encoding="utf-8")
        diagnostics = (ROOT / "godot/Scripts/UI/PerformanceDiagnosticsOverlay.cs").read_text(encoding="utf-8")

        self.assertIn("AdaptiveResolutionAvailable => OS.HasFeature(\"android\")", profile)
        self.assertIn("DrsWindowSeconds", profile)
        self.assertIn("DrsSlowFrameThreshold", profile)
        self.assertIn("Performance.Monitor.TimeProcess", profile)
        self.assertIn("MissedFrameRatio >= .12f", profile)
        self.assertIn("MissedFrameRatio <= .01f", profile)
        self.assertIn("gpuPressureLikely", profile)
        self.assertIn("cpuHeadroomAvailable", profile)
        self.assertIn("_rootViewport.Scaling3DScale = _runtimeScale", profile)
        self.assertIn("Dynamic 3D scale", diagnostics)
        self.assertIn("دقة العرض الديناميكية", diagnostics)
        self.assertIn("FSR1/FSR2 modes are Forward+-only", profile)
        self.assertIn('scaling_3d_mode", 0', profile)

    def test_display_options_are_reachable_from_bilingual_settings_ui(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs").read_text(encoding="utf-8")
        for ui_label in (
            "Render scale", "Texture mipmaps", "Shadows", "Shadow quality",
            "Shadow distance", "Distant LOD detail", "Soft particles"
        ):
            self.assertIn('"' + ui_label + '"', source)
        self.assertIn('GameLocale.Text("تفاصيل الرسوم", "Graphics Details")', source)
        self.assertIn("settingsScroll = GUI.BeginScrollView(view, settingsScroll, content)", source)

    def test_playerprefs_menu_settings_round_trip_contains_graphics_options(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs").read_text(encoding="utf-8")
        for key in (
            "eotr.settings.renderScale", "eotr.settings.textureMipmapLimit",
            "eotr.settings.shadowsEnabled", "eotr.settings.shadowQuality",
            "eotr.settings.shadowDistance", "eotr.settings.lodDetailScale",
            "eotr.settings.softParticles"
        ):
            self.assertIn(key, source)


if __name__ == "__main__":
    unittest.main()
