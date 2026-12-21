import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GODOT = ROOT / "godot"


class AndroidDeviceAcceptanceLoggingTests(unittest.TestCase):
    def test_android_swappy_frame_pacing_and_high_refresh_target_rates_are_enabled(self):
        project = (GODOT / "project.godot").read_text(encoding="utf-8")
        menu = (GODOT / "Scripts/UI/MainMenuController.cs").read_text(encoding="utf-8")
        state = (GODOT / "Scripts/Core/GameState.cs").read_text(encoding="utf-8")
        self.assertIn("window/frame_pacing/android/enable_frame_pacing=true", project)
        self.assertIn("window/frame_pacing/android/swappy_mode=2", project)
        self.assertIn('"Target frame rate (30 / 60 / 90 / 120)"', menu)
        self.assertIn("30, 120, 30, GameState.Instance.TargetFrameRate", menu)
        self.assertIn("TargetFrameRate is 30 or 60 or 90 or 120", state)

    def test_android_sensor_bridge_returns_sentinels_when_api_or_platform_is_unavailable(self):
        telemetry = (GODOT / "Scripts/Systems/AndroidDeviceTelemetry.cs").read_text(encoding="utf-8")
        for contract in (
            'Engine.GetSingleton("AndroidRuntime")',
            'Engine.GetSingleton("JavaClassWrapper")',
            'WrapJavaClass("android.os.Build$VERSION")',
            'Call("getApplicationContext")',
            'Call("getSystemService", "power")',
            'Call("getCurrentThermalStatus")',
            'ACTION_BATTERY_CHANGED',
            'Call("registerReceiver", default(Variant), _batteryFilter)',
            'GetIntExtra(batteryIntent, "temperature", -1)',
            '["battery_temp_c"] = -1.0',
            '["thermal_status"] = -1',
            '["thermal_status_label"] = "unavailable"',
            'Call("get_exception")',
        ):
            self.assertIn(contract, telemetry)

    def test_android_device_acceptance_recorder_flushes_real_sensor_and_engine_samples(self):
        recorder = (GODOT / "Scripts/Systems/DeviceAcceptanceRecorder.cs").read_text(encoding="utf-8")
        project = (GODOT / "project.godot").read_text(encoding="utf-8")
        diagnostics = (GODOT / "Scripts/UI/PerformanceDiagnosticsOverlay.cs").read_text(encoding="utf-8")
        for contract in (
            'OS.GetName() != "Android"',
            'user://device_acceptance_',
            "SampleIntervalSeconds = 5.0",
            "battery_percent",
            "battery_temp_c",
            "thermal_status",
            "TimeProcess",
            "TimePhysicsProcess",
            "StoreLine",
            "Flush()",
        ):
            self.assertIn(contract, recorder)
        self.assertIn('AndroidDeviceTelemetry="*res://Scripts/Systems/AndroidDeviceTelemetry.cs"', project)
        self.assertIn('DeviceAcceptanceRecorder="*res://Scripts/Systems/DeviceAcceptanceRecorder.cs"', project)
        self.assertIn("BuildBatterySummary()", diagnostics)
        self.assertIn('DeviceAcceptanceRecorder', diagnostics)


if __name__ == "__main__":
    unittest.main()
