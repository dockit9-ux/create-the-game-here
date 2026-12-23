import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(relative_path: str) -> str:
    return (ROOT / relative_path).read_text(encoding="utf-8")


class UnityEditorToolMigrationTests(unittest.TestCase):
    def test_game_data_bootstrapper_is_represented_by_the_godot_catalogue(self):
        source = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        target = read("godot/Scripts/Core/GameCatalog.cs")

        for source_contract in (
            "LoadTrainingSword", "LoadAllTransformations", "LoadSpecialTechniqueCatalogue",
            "LoadStoryNPCs", "LoadStarterArmour", "LoadStarterItems",
            "LoadCraftingRecipes", "LoadAllBosses", "LoadMapLocations",
            "LoadAllRegions", "LoadStoryQuests", "LoadStarterSkills",
        ):
            self.assertIn(source_contract, source)

        for target_catalogue in (
            "Weapons", "Armours", "Items", "Recipes", "Forms",
            "Abilities", "Enemies", "Bosses", "Skills", "QuestList", "Quests",
            "Npcs", "Regions", "MapLocations",
        ):
            self.assertIn(target_catalogue, target)

        for data_id in (
            "weapon.training_sword", "armour.traveler", "item.healing_herb",
            "item.rift_shard", "recipe.greater_healing",
            "form.rift_awakening", "form.wildheart_ascension",
            "form.astral_ascendant", "form.rift_sovereign",
            "quest.first_echoes", "quest.rift_hunt", "quest.shards_for_scholar",
            "quest.old_bridge", "quest.ember.ashen_forge",
            "quest.frost.blueglass_cavern", "quest.mire.drowned_chapel",
            "quest.citadel.void_vault", "npc.mira", "boss.verdant_guardian",
            "verdant_reach", "ember_scar", "frostveil", "drowned_mire",
            "hollow_citadel",
        ):
            self.assertIn(data_id, target)

        self.assertIn("GetDialogueGraphIssues", target)
        self.assertIn("CreateSafe(", target)

    def test_generated_art_postprocessor_is_replaced_by_godot_import_plugin(self):
        unity = read("Assets/EchoesOfTheRift/Editor/GeneratedArtAssetPostprocessor.cs")
        godot = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")

        for contract in (
            "OnPreprocessModel()", "OnPostprocessModel(GameObject root)",
            "SkinnedMeshRenderer", "AvatarSetup.CreateFromThisModel",
            "BuildHeroPrefab", "BlendTreeType.Simple1D", "LODGroup",
            "MeshCollider", "OnPostprocessAllAssets",
        ):
            self.assertIn(contract, unity)

        for contract in (
            "ResolveProfile", "ValidateHeroRig", "ValidateActorRig",
            "ApplyTerrainCollisionProfile", "ApplyLodProfile",
            "ApplyOriginalEnvironmentShaders", "ApplyOriginalCharacterMaterials",
            "RequiredBoneNames", "RequiredBaseClips",
            "eotr_character_pbr_mobile.gdshader",
            "eotr_triplanar_pbr.gdshader",
        ):
            self.assertIn(contract, godot)

        self.assertIn("EditorScenePostImportPlugin", godot)
        self.assertIn("AddScenePostImportPlugin", plugin)
        self.assertIn("ValidateAndBuildDerivedScenes", plugin)
        self.assertIn("BuildDerivedScenes", plugin)

    def test_main_menu_scene_builder_is_replaced_by_authored_godot_startup_scenes(self):
        unity = read("Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs")
        menu_scene = read("godot/scenes/main_menu.tscn")
        menu_controller = read("godot/Scripts/UI/MainMenuController.cs")
        opening = read("godot/Scripts/UI/OpeningCinematic.cs")
        project = read("godot/project.godot")

        for contract in ("BuildOpeningScene", "BuildMainMenuScene", "SetBuildSceneOrder",
                         "MainMenu.unity", "OpeningCinematic.unity"):
            self.assertIn(contract, unity)

        self.assertIn("MainMenuController.cs", menu_scene)
        self.assertIn("OpeningCinematic", opening)
        self.assertIn('run/main_scene="res://scenes/main_menu.tscn"', project)
        for action in ("continue", "new_game", "load", "settings", "language", "credits", "exit"):
            self.assertIn(f'AddButton("{action}"', menu_controller)
        opening_scene = read("godot/scenes/opening_cinematic.tscn")
        self.assertIn("OpeningCinematic.cs", opening_scene)
        self.assertIn('ChangeSceneToFile("res://scenes/opening_cinematic.tscn")', menu_controller)

    def test_mobile_input_project_setup_is_replaced_by_godot_inputmap_and_touch_controls(self):
        unity = read("Assets/EchoesOfTheRift/Editor/MobileInputProjectSetup.cs")
        project = read("godot/project.godot")
        controls = read("godot/Scripts/UI/MobileControls.cs")

        self.assertIn("EnsureConfigured", unity)
        self.assertIn("InputSystemOnly", unity)
        self.assertIn("ValidateActiveInputHandler", unity)
        for action in (
            "move_left", "move_right", "move_forward", "move_back",
            "jump", "sprint", "attack_light", "attack_heavy",
            "dodge", "block", "interact", "transform",
            "ability_primary", "ability_secondary", "ability_cycle",
        ):
            self.assertIn(f"{action}=", project)
        self.assertIn("[input]", project)
        for contract in ("InputEventScreenTouch", "InputEventScreenDrag",
                         "LeftHandedLayout", "ControlScale", "SetMobileAction",
                         "SetMobileMove", "SetMobileCameraDelta"):
            self.assertIn(contract, controls)

    def test_mobile_urp_setup_is_replaced_by_android_mobile_renderer_and_quality_validator(self):
        unity = read("Assets/EchoesOfTheRift/Editor/MobileUrpProjectSetup.cs")
        project = read("godot/project.godot")
        validator = read("godot/addons/eotr_art_pipeline/MobileProjectConfigurationValidator.cs")
        profile = read("godot/Scripts/Systems/MobilePerformanceProfile.cs")

        self.assertIn("UniversalRenderPipelineAsset", unity)
        self.assertIn("ValidateActivePipeline", unity)
        self.assertIn('renderer/rendering_method="mobile"', project)
        self.assertIn('renderer/rendering_method.mobile="mobile"', project)
        self.assertIn("ValidateAndReport", validator)
        self.assertIn("import_etc2_astc", validator)
        for preset in ("low", "medium", "high", "ultra"):
            self.assertIn(f'"{preset}"', profile)
        self.assertIn("DirectionalShadowMode", profile)
        self.assertIn("MSAA", profile)
        self.assertIn("world_reflection_probe", profile)
        for unsupported in ("ssao_enabled", "ssil_enabled", "sdfgi_enabled",
                            "voxel_gi", "volumetric_fog_enabled", "ssr_enabled"):
            self.assertNotIn(unsupported, profile)

    def test_premium_ui_setup_has_a_godot_theme_and_licensed_arabic_font_with_device_acceptance_pending(self):
        unity = read("Assets/EchoesOfTheRift/Editor/PremiumUiProjectSetup.cs")
        plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        factory = read("godot/Scripts/UI/PremiumCanvasUIFactory.cs")
        locale = read("godot/Scripts/Core/LocaleService.cs")
        project = read("godot/project.godot")
        font = ROOT / "godot/fonts/NotoSansArabic-Variable.ttf"
        license = ROOT / "godot/fonts/licenses/OFL.txt"
        theme = ROOT / "godot/themes/eotr_ui_theme.tres"
        runtime_test = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("EnsureTextMeshProResources", unity)
        self.assertIn("GeneratePremiumMobileTheme", plugin)
        self.assertIn("ui/themes/eotr_mobile_theme.tres", plugin)
        self.assertIn("PremiumCanvasUIFactory", factory)
        self.assertIn("ApplySafeArea", factory)
        self.assertIn("LayoutDirectionEnum.Rtl", locale)
        self.assertIn("Control.TextDirection.Rtl", locale)
        self.assertIn("case Label label:", locale)
        self.assertIn("case RichTextLabel richTextLabel:", locale)
        self.assertIn("case Button button:", locale)
        self.assertIn("case LineEdit lineEdit:", locale)
        self.assertIn("case TextEdit textEdit:", locale)
        self.assertNotIn("TextDirectionEnum", locale)
        self.assertIn("TextServer", factory)
        self.assertTrue(font.is_file() and font.stat().st_size > 100_000)
        self.assertTrue(license.is_file())
        self.assertIn("SIL OPEN FONT LICENSE Version 1.1", license.read_text(encoding="utf-8"))
        self.assertTrue(theme.is_file())
        bootstrap_theme = theme.read_text(encoding="utf-8")
        self.assertIn("default_font_size = 18", bootstrap_theme)
        self.assertNotIn("ext_resource", bootstrap_theme)
        self.assertNotIn("NotoSansArabic-Variable.ttf", bootstrap_theme)
        # The editor import plugin loads the licensed embedded font and applies
        # it to the generated premium theme after the first filesystem scan.
        self.assertIn('private const string ArabicFontPath = "res://fonts/NotoSansArabic-Variable.ttf"', plugin)
        self.assertIn("GD.Load<FontFile>(ArabicFontPath)", plugin)
        self.assertIn("DefaultFont = arabicFont", plugin)
        self.assertIn("GD.Load<FontFile>(", plugin)
        self.assertIn('"res://fonts/NotoSansArabic-Variable.ttf"', plugin)
        self.assertIn("DefaultFont = arabicFont", plugin)
        self.assertIn('configuredThemePath != "res://ui/themes/eotr_mobile_theme.tres"', runtime_test)
        self.assertIn("theme.DefaultFont?.GetInstanceId() == embeddedArabicFont.GetInstanceId()", runtime_test)
        self.assertIn('theme/custom="res://themes/eotr_ui_theme.tres"', project)
        self.assertIn("TestEmbeddedArabicFontAndBidi()", runtime_test)
        self.assertIn("embedded_noto_arabic_font_covers_arabic_latin_and_applies_rtl_ltr_text_direction", runtime_test)
        self.assertIn("shaping", read("Documentation/ANDROID_ARABIC_FONT_ACCEPTANCE.md"))
        # Device shaping, clipping, safe-area and mixed-direction screenshots stay
        # open until the target Android phone is exercised.

    def test_graybox_scene_builder_is_superseded_by_original_art_region_world_builders(self):
        unity = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        region_catalog = read("godot/Scripts/World/RegionSceneCatalog.cs")
        population = read("godot/Scripts/World/RegionPopulationComposer.cs")

        self.assertIn("EnsureGeneratedForCloudBuild", unity)
        self.assertIn("CreateRegionalEncounters", unity)
        self.assertIn("CreateRegionalHazard", unity)
        self.assertIn("CreateVillageSettlement", unity)
        self.assertIn("No placeholder environment is created", world_builder)
        self.assertIn("LoadThreadedRequest", world_builder)
        self.assertIn("RegionSceneCatalog.TryGetArtScenePath", world_builder)
        self.assertIn("TryCompose", world_builder)
        for region in ("verdant_reach", "ember_scar", "frostveil",
                       "drowned_mire", "hollow_citadel"):
            self.assertIn(region, region_catalog)
        self.assertIn("TryCompose", population)
        self.assertIn("RegionPopulationCatalog", population)

    def test_unity_android_build_tool_is_replaced_by_release_gated_godot_android_workflow(self):
        unity = read("Assets/EchoesOfTheRift/Editor/UnityAndroidBuild.cs")
        android = read(".github/workflows/godot-android.yml")
        validator = read("godot/tools/validate_release_gate.py")
        source_workflow = read(".github/workflows/godot-source-validation.yml")

        self.assertIn("BuildPipeline.BuildPlayer", unity)
        self.assertIn("AndroidArchitecture.ARM64", unity)
        self.assertIn("final_acceptance_confirmed", android)
        self.assertIn("Enforce complete-game release gates before any Android toolchain setup", android)
        self.assertIn("validate_release_gate.py", android)
        self.assertIn("Android Debug", android)
        self.assertIn("arm64-v8a", android)
        self.assertIn("REQUIRED_GATES", validator)
        self.assertIn("release_ready", validator)
        self.assertIn("Evaluate Android release acceptance separately from no-export source validation", source_workflow)
        self.assertIn("Android package export allowed: {ready}", source_workflow)
        self.assertNotIn("if: steps.release-gate.outputs.ready == 'true'", source_workflow)

    def test_validation_scene_builder_is_replaced_by_godot_headless_test_runner_scene(self):
        unity = read("Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs")
        scene = read("godot/scenes/test_runner.tscn")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        workflow = read(".github/workflows/godot-source-validation.yml")

        self.assertIn("ValidationSceneBuilder", unity)
        self.assertIn("Generate()", unity)
        self.assertIn("res://Scripts/Tests/TestRunner.cs", scene)
        self.assertIn("GODOT_TESTS_PASSED=", workflow)
        for family in ("World", "Quest", "Combat", "Save", "Hero", "Region"):
            self.assertIn(family, runner)
        self.assertIn("TestHeroAssetImport", runner)
        self.assertIn("all_five_regions_have_catalogued_enemy_boss_and_npc_population", runner)
        self.assertIn("RegionPopulationComposer.TryCompose", runner)


    def test_mobile_touch_controls_have_multitouch_role_state_and_focus_loss_cleanup(self):
        controls = read("godot/Scripts/UI/MobileControls.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        for marker in (
            "ActiveActionPointerCount", "ActiveTouchPointerCount",
            "HasMovePointer", "HasCameraPointer", "HasPinchPointer",
            "HandleTouch", "HandleDrag", "ResetPointers",
            "_player?.SetMobileZoomDelta", "_player?.SetMobileCameraDelta",
        ):
            self.assertIn(marker, controls)
        self.assertIn("controls._Input(new InputEventScreenTouch", runner)
        self.assertIn("controls._Input(new InputEventScreenDrag", runner)
        self.assertIn("controls._Notification(2017)", runner)
        self.assertIn("mobile_controls_route_simultaneous_move_camera_pinch_pointers_and_cancel_cleanly", runner)


if __name__ == "__main__":
    unittest.main()
