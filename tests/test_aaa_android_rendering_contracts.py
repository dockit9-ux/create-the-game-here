import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GODOT = ROOT / "godot"


class AndroidAaaRenderingContractTests(unittest.TestCase):
    def test_orm_shader_uses_the_required_mobile_pbr_channel_contract(self):
        shader = (GODOT / "Shaders/Mobile/triplanar_pbr_orm.gdshader").read_text(encoding="utf-8")
        self.assertIn("shader_type spatial", shader)
        self.assertIn("hint_normal", shader)
        self.assertIn("detail_normal_texture", shader)
        self.assertIn("AO = clamp(orm.r", shader)
        self.assertIn("ROUGHNESS = clamp(orm.g", shader)
        self.assertIn("METALLIC = clamp(orm.b", shader)
        self.assertIn("MODEL_NORMAL_MATRIX", shader)

    def test_mobile_water_uses_depth_absorption_and_shoreline_foam_without_screen_copy(self):
        shader = (GODOT / "Shaders/Mobile/water_surface.gdshader").read_text(encoding="utf-8")
        self.assertIn("hint_depth_texture", shader)
        self.assertIn("INV_PROJECTION_MATRIX", shader)
        self.assertIn("depth_absorption", shader)
        self.assertIn("shore_foam", shader)
        self.assertIn("foam_color", shader)
        self.assertNotIn("hint_screen_texture", shader)

    def test_foliage_shader_has_wind_and_player_proximity_bending(self):
        shader = (GODOT / "Shaders/Mobile/foliage_wind.gdshader").read_text(encoding="utf-8")
        self.assertIn("wind_direction", shader)
        self.assertIn("wind_speed", shader)
        self.assertIn("player_world_position", shader)
        self.assertIn("player_bend_radius", shader)
        self.assertIn("MODEL_MATRIX", shader)
        self.assertIn("ALPHA_SCISSOR_THRESHOLD", shader)

    def test_adaptive_resolution_is_runtime_controlled_and_persisted(self):
        runtime = (GODOT / "Scripts/Systems/MobilePerformanceProfile.cs").read_text(encoding="utf-8")
        state = (GODOT / "Scripts/Core/GameState.cs").read_text(encoding="utf-8")
        menu = (GODOT / "Scripts/UI/MainMenuController.cs").read_text(encoding="utf-8")
        tests = (GODOT / "Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        self.assertIn("Performance.Monitor.TimeProcess", runtime)
        self.assertIn("Performance.Monitor.TimePhysicsProcess", runtime)
        self.assertIn("EvaluateAdaptiveRenderScale", runtime)
        self.assertIn("HasRenderProfileChanged", runtime)
        self.assertIn("_lastBaseScale", runtime)
        self.assertIn("AdaptiveResolutionEnabled", state)
        self.assertIn("AdaptiveResolutionEnabled", menu)
        self.assertIn("mobile_adaptive_resolution_downscales", tests)

    def test_hero_animation_tree_has_ground_air_blends_and_one_shot_action_layer(self):
        source = (GODOT / "Scripts/Actors/HeroAnimationDriver.cs").read_text(encoding="utf-8")
        self.assertIn("AnimationTree", source)
        self.assertIn("AnimationNodeBlendSpace1D", source)
        self.assertIn("AnimationNodeBlend2", source)
        self.assertIn("AnimationNodeOneShot", source)
        self.assertIn('GroundAirNode), 0, new StringName(GroundSpaceNode)', source)
        self.assertIn('GroundAirNode), 1, new StringName(AirSpaceNode)', source)
        self.assertIn('ActionNode), 0, new StringName(GroundAirNode)', source)
        self.assertIn('ActionNode), 1, new StringName(ActionClipNode)', source)
        self.assertIn('new StringName("output"), 0, new StringName(ActionNode)', source)
        self.assertIn("BuildAnimationTree", source)
        self.assertIn("CreateAnimationTreeGraph", source)
        self.assertIn("PlayLocomotionClip", source)

    def test_regional_sky_uses_half_resolution_clouds_and_no_per_frame_time_uniform(self):
        shader = (GODOT / "Shaders/Mobile/regional_sky.gdshader").read_text(encoding="utf-8")
        self.assertIn("shader_type sky", shader)
        self.assertIn("render_mode use_half_res_pass", shader)
        self.assertIn("AT_HALF_RES_PASS", shader)
        self.assertIn("HALF_RES_COLOR", shader)
        self.assertIn("combined_cloud_alpha", shader)
        self.assertIn("day_factor", shader)
        self.assertIn("sun_direction", shader)
        self.assertNotIn("TIME", shader)

    def test_region_color_lut_is_a_compact_3d_texture_with_five_region_grades(self):
        source = (GODOT / "Scripts/Systems/MobileColorLutFactory.cs").read_text(encoding="utf-8")
        self.assertIn("ImageTexture3D", source)
        self.assertIn("private const int LutSize = 16", source)
        self.assertIn("Image.Format.Rgb8", source)
        for region in ("verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"):
            self.assertIn(f"\"{region}\"", source)

    def test_authored_region_world_integrates_sky_aces_glow_and_color_lut(self):
        source = (GODOT / "Scripts/World/WorldBuilder.cs").read_text(encoding="utf-8")
        self.assertIn("BGMode.Sky", source)
        self.assertIn("ToneMapper.Aces", source)
        self.assertIn("TonemapWhite = 2.0f", source)
        self.assertIn("GlowEnabled = true", source)
        self.assertIn("GlowHdrThreshold", source)
        self.assertIn("MobileColorLutFactory.CreateForRegion", source)
        self.assertIn("AdjustmentColorCorrection = colorLut", source)

    def test_regional_atmosphere_updates_day_weather_and_sky_wind_at_a_paced_rate(self):
        source = (GODOT / "Scripts/World/WorldAtmosphere.cs").read_text(encoding="utf-8")
        self.assertIn("ApplyWeatherSkyProfile", source)
        self.assertIn("cloud_coverage", source)
        self.assertIn("cloud_opacity", source)
        self.assertIn("wind_offset", source)
        self.assertIn("day_factor", source)
        self.assertIn("_skyUpdateClock >= .5", source)
        self.assertIn("_lastSkySunDirection.DistanceTo", source)

    def test_mobile_shadow_presets_use_bounded_two_split_cascades_and_bias(self):
        source = (GODOT / "Scripts/Systems/MobilePerformanceProfile.cs").read_text(encoding="utf-8")
        self.assertIn("ShadowMode.Parallel2Splits", source)
        self.assertIn("DirectionalShadowFadeStart", source)
        self.assertIn("DirectionalShadowSplit1", source)
        self.assertIn("ShadowBias", source)
        self.assertIn("ShadowNormalBias", source)
        self.assertIn("DirectionalShadowPancakeSize", source)

    def test_mobile_renderer_and_android_texture_import_remain_selected(self):
        project = (GODOT / "project.godot").read_text(encoding="utf-8")
        self.assertIn('renderer/rendering_method.mobile="mobile"', project)
        self.assertIn("textures/vram_compression/import_etc2_astc=true", project)

    def test_shader_templates_are_not_mistaken_for_finished_scene_integration(self):
        readme = (GODOT / "Shaders/Mobile/README.md").read_text(encoding="utf-8")
        self.assertIn("templates", readme)
        self.assertIn("Realme X2 Pro profiling", readme)
        self.assertIn("LightmapGI", readme)
        self.assertIn("MultiMeshInstance3D", readme)


    def test_android_frame_pacing_and_high_refresh_target_rates_are_enabled(self):
        project = (GODOT / "project.godot").read_text(encoding="utf-8")
        menu = (GODOT / "Scripts/UI/MainMenuController.cs").read_text(encoding="utf-8")
        state = (GODOT / "Scripts/Core/GameState.cs").read_text(encoding="utf-8")
        self.assertIn("window/frame_pacing/android/enable_frame_pacing=true", project)
        self.assertIn("window/frame_pacing/android/swappy_mode=2", project)
        self.assertIn('"Target frame rate (30 / 60 / 90 / 120)"', menu)
        self.assertIn("30, 120, 30, GameState.Instance.TargetFrameRate", menu)
        self.assertIn("TargetFrameRate is 30 or 60 or 90 or 120", state)

    def test_android_device_telemetry_is_optional_and_records_real_sensor_values(self):
        telemetry = (GODOT / "Scripts/Systems/AndroidDeviceTelemetry.cs").read_text(encoding="utf-8")
        recorder = (GODOT / "Scripts/Systems/DeviceAcceptanceRecorder.cs").read_text(encoding="utf-8")
        project = (GODOT / "project.godot").read_text(encoding="utf-8")
        diagnostics = (GODOT / "Scripts/UI/PerformanceDiagnosticsOverlay.cs").read_text(encoding="utf-8")
        for token in (
            'Engine.GetSingleton("AndroidRuntime")',
            'WrapJavaClass("android.os.Build$VERSION")',
            'Call("getApplicationContext")',
            'Call("getSystemService", "power")',
            'Call("getCurrentThermalStatus")',
            'ACTION_BATTERY_CHANGED',
            'GetIntExtra(batteryIntent, "temperature", -1)',
            '"battery_temp_c"',
            '"thermal_status_label"',
        ):
            self.assertIn(token, telemetry)
        for token in (
            'OS.GetName() != "Android"',
            "user://device_acceptance_",
            "battery_percent",
            "battery_temp_c",
            "thermal_status",
            "TimeProcess",
            "TimePhysicsProcess",
            "Flush()",
        ):
            self.assertIn(token, recorder)
        self.assertIn('AndroidDeviceTelemetry="*res://Scripts/Systems/AndroidDeviceTelemetry.gd"', project)
        self.assertIn('DeviceAcceptanceRecorder="*res://Scripts/Systems/DeviceAcceptanceRecorder.cs"', project)
        self.assertIn('BuildBatterySummary()', diagnostics)
        self.assertIn('DeviceAcceptanceRecorder', diagnostics)


if __name__ == "__main__":
    unittest.main()
