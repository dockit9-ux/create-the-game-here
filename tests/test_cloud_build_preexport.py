import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class CloudBuildPreExportTests(unittest.TestCase):
    def test_preexport_hook_is_public_and_in_editor_folder(self):
        path = ROOT / "Assets/Editor/CloudBuildPreExport.cs"
        self.assertTrue(path.is_file())
        source = path.read_text(encoding="utf-8")
        self.assertIn("public static class CloudBuildPreExport", source)
        self.assertIn("public static void PreExport()", source)
        self.assertIn("6000.3.30f1", source)

    def test_preexport_does_not_start_a_player_build(self):
        source = (ROOT / "Assets/Editor/CloudBuildPreExport.cs").read_text(encoding="utf-8")
        self.assertNotIn("BuildPipeline.BuildPlayer", source)
        self.assertIn("EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android", source)
        self.assertIn("MobileUrpProjectSetup.ValidateActivePipeline()", source)

    def test_preexport_configures_and_validates_the_new_input_system(self):
        source = (ROOT / "Assets/Editor/CloudBuildPreExport.cs").read_text(encoding="utf-8")
        self.assertIn("MobileInputProjectSetup.EnsureConfigured()", source)
        self.assertIn("MobileInputProjectSetup.ValidateActiveInputHandler()", source)
        self.assertIn("Input System (New)", source)

    def test_android_player_settings_match_master_prompt(self):
        source = (ROOT / "Assets/Editor/CloudBuildPreExport.cs").read_text(encoding="utf-8")
        for setting in (
            "ScriptingImplementation.IL2CPP",
            "AndroidArchitecture.ARM64",
            "AndroidSdkVersions.AndroidApiLevel30",
            "AndroidSdkVersions.AndroidApiLevelAuto",
            "PlayerSettings.Android.startInFullscreen = true",
            "UIOrientation.LandscapeLeft",
            "allowedAutorotateToPortrait = false",
            "allowedAutorotateToPortraitUpsideDown = false",
            "EditorUserBuildSettings.buildAppBundle = false",
        ):
            self.assertIn(setting, source)

    def test_startup_validation_and_five_region_scene_paths_are_required(self):
        source = (ROOT / "Assets/Editor/CloudBuildPreExport.cs").read_text(encoding="utf-8")
        for scene in (
            "MainMenu.unity", "OpeningCinematic.unity", "ValidationScene.unity",
            "VerdantReach.unity", "EmberScar.unity", "Frostveil.unity",
            "DrownedMire.unity", "HollowCitadel.unity",
        ):
            self.assertIn(scene, source)
        self.assertIn("RegionGrayboxSceneBuilder.EnsureGeneratedForCloudBuild()", source)

    def test_regional_generation_is_noninteractive_and_graybox_only(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs").read_text(encoding="utf-8")
        self.assertIn("EnsureGeneratedForCloudBuild()", source)
        self.assertIn("BuildRegion(region, path", source)
        self.assertIn("not final production art", source)


if __name__ == "__main__":
    unittest.main()
