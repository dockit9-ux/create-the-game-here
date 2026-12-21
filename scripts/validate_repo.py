#!/usr/bin/env python3
"""Repository checks only; this does not compile Unity C# or create an APK."""

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EXPECTED_EDITOR = "6000.3.30f1"
EXPECTED_PACKAGES = {
    "com.unity.inputsystem": "1.20.2",
    "com.unity.render-pipelines.universal": "17.3.0",
    "com.unity.modules.animation": "1.0.0",
    "com.unity.modules.audio": "1.0.0",
    "com.unity.modules.particlesystem": "1.0.0",
}
REQUIRED_FILES = (
    "README.md", ".gitignore", ".gitattributes",
    "ProjectSettings/ProjectVersion.txt", "Packages/manifest.json",
    "Assets/EchoesOfTheRift/Runtime/EchoesOfTheRift.Runtime.asmdef",
    "Assets/EchoesOfTheRift/Editor/EchoesOfTheRift.Editor.asmdef",
    "Assets/EchoesOfTheRift/Runtime/Player/ThirdPersonPlayerMotor.cs",
    "Assets/EchoesOfTheRift/Runtime/Camera/OrbitCameraRig.cs",
    "Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs",
    "Assets/EchoesOfTheRift/Runtime/Art/ProceduralStickWarrior.cs",
    "Assets/EchoesOfTheRift/Runtime/Art/ProceduralRiftCreature.cs",
    "Assets/EchoesOfTheRift/Runtime/Combat/DamageInfo.cs",
    "Assets/EchoesOfTheRift/Runtime/Combat/CombatHealth.cs",
    "Assets/EchoesOfTheRift/Runtime/Combat/EnergyResource.cs",
    "Assets/EchoesOfTheRift/Runtime/Combat/WeaponDefinition.cs",
    "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs",
    "Assets/EchoesOfTheRift/Runtime/Pooling/RuntimeObjectPool.cs",
    "tests/test_runtime_pooling.py",
    "Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs",
    "tests/test_enemy_line_of_sight.py",
    "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationDefinition.cs",
    "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs",
    "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationVisualSet.cs",
    "Assets/EchoesOfTheRift/Editor/GeneratedArtAssetPostprocessor.cs",
    "Assets/EchoesOfTheRift/Tests/EditMode/TransformationUnlockSaveTests.cs",
    "Assets/EchoesOfTheRift/Tests/PlayMode/TransformationVisualSetPlayModeTests.cs",
    "Tools/Blender/generate_eotr_assets.py",
    "tests/test_generated_art_pipeline.py",
    ".github/workflows/blender-art-pipeline.yml",
    "Assets/EchoesOfTheRift/Runtime/Abilities/AbilityDefinition.cs",
    "Assets/EchoesOfTheRift/Runtime/Abilities/PlayerAbilityCaster.cs",
    "Assets/EchoesOfTheRift/Runtime/Abilities/RiftAbilityProjectile.cs",
    "Assets/EchoesOfTheRift/Runtime/Localization/GameLocale.cs",
    "Assets/EchoesOfTheRift/Runtime/NPCs/NPCDefinition.cs",
    "Assets/EchoesOfTheRift/Runtime/NPCs/DialogueSession.cs",
    "Assets/EchoesOfTheRift/Runtime/NPCs/NPCInteractable.cs",
    "Assets/EchoesOfTheRift/Runtime/NPCs/AmbientVillagerWanderBehaviour.cs",
    "tests/test_quest_completion_dialogue.py",
    "tests/test_village_ambient_life.py",
    "Assets/EchoesOfTheRift/Runtime/Bosses/BossDefinition.cs",
    "Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs",
    "Assets/EchoesOfTheRift/Runtime/Bosses/BossRiftProjectile.cs",
    "Assets/EchoesOfTheRift/Runtime/Bosses/BossProgression.cs",
    "Assets/EchoesOfTheRift/Runtime/Localization/GameLocale.cs",
    "Assets/EchoesOfTheRift/Runtime/Inventory/InventoryItemDefinition.cs",
    "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerInventory.cs",
    "Assets/EchoesOfTheRift/Runtime/Inventory/ArmourDefinition.cs",
    "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerEquipment.cs",
    "Assets/EchoesOfTheRift/Runtime/Progression/PlayerProgression.cs",
    "Assets/EchoesOfTheRift/Runtime/Progression/SkillDefinition.cs",
    "Assets/EchoesOfTheRift/Runtime/Quests/QuestDefinition.cs",
    "Assets/EchoesOfTheRift/Runtime/Quests/QuestSignalBus.cs",
    "Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs",
    "Assets/EchoesOfTheRift/Runtime/World/IWorldInteractable.cs",
    "Assets/EchoesOfTheRift/Runtime/World/PlayerInteractor.cs",
    "Assets/EchoesOfTheRift/Runtime/World/TreasureCache.cs",
    "Assets/EchoesOfTheRift/Runtime/World/WorldRegionDefinition.cs",
    "Assets/EchoesOfTheRift/Runtime/World/WorldRegionLoader.cs",
    "Assets/EchoesOfTheRift/Runtime/World/WorldRegionGate.cs",
    "Assets/EchoesOfTheRift/Runtime/World/WorldDiscoveryState.cs",
    "Assets/EchoesOfTheRift/Runtime/World/WorldPersistentState.cs",
    "tests/test_world_persistence.py",
    "tests/test_mobile_graphics_settings.py",
    "Assets/EchoesOfTheRift/Runtime/World/WorldAtmosphereController.cs",
    "Assets/EchoesOfTheRift/Runtime/World/RegionSpawnPoint.cs",
    "Assets/EchoesOfTheRift/Runtime/World/RegionDiscoveryTrigger.cs",
    "Assets/EchoesOfTheRift/Runtime/World/WorldMapLocationDefinition.cs",
    "tests/test_region_content.py",
    "tests/test_region_quests.py",
    "Assets/EchoesOfTheRift/Runtime/World/WorldShrineInteractable.cs",
    "Assets/EchoesOfTheRift/Runtime/World/WorldMapDiscoveryTrigger.cs",
    "Assets/EchoesOfTheRift/Runtime/World/WorldMapController.cs",
    "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs",
    "Assets/EchoesOfTheRift/Runtime/Settings/AudioChannelSource.cs",
    "Assets/EchoesOfTheRift/Runtime/Player/LockOnTargeting.cs",
    "Assets/EchoesOfTheRift/Runtime/Crafting/CraftingRecipeDefinition.cs",
    "Assets/EchoesOfTheRift/Runtime/Crafting/PlayerCraftingController.cs",
    "Assets/EchoesOfTheRift/Runtime/Crafting/CraftingStationInteractable.cs",
    "Assets/EchoesOfTheRift/Runtime/Shops/PlayerEquipmentShopController.cs",
    "Assets/EchoesOfTheRift/Runtime/Shops/ShopkeeperInteractable.cs",
    "Assets/EchoesOfTheRift/Runtime/UI/PlayerInventoryOverlay.cs",
    "Assets/EchoesOfTheRift/Runtime/UI/QuestJournalOverlay.cs",
    "Assets/EchoesOfTheRift/Runtime/World/ResourceNodeInteractable.cs",
    "Assets/EchoesOfTheRift/Runtime/World/AncientLockedDoorInteractable.cs",
    "Assets/EchoesOfTheRift/Runtime/World/AncientLeverInteractable.cs",
    "Assets/EchoesOfTheRift/Runtime/World/CampfireRestInteractable.cs",
    "Assets/EchoesOfTheRift/Runtime/World/EnvironmentalHazard.cs",
    "Assets/EchoesOfTheRift/Runtime/World/DestructibleWorldObject.cs",
    "Assets/EchoesOfTheRift/Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs",
    "Assets/EchoesOfTheRift/Runtime/UI/MobileTouchControlsOverlay.cs",
    "Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs",
    "tests/test_region_scene_versioning.py",
    "tests/test_region_weather.py",
    "Assets/EchoesOfTheRift/Runtime/Save/GameSaveData.cs",
    "Assets/EchoesOfTheRift/Runtime/Save/SaveService.cs",
    "Assets/EchoesOfTheRift/Runtime/Save/PlayerSaveController.cs",
    "Assets/EchoesOfTheRift/Runtime/UI/BasicGameplayHUD.cs",
    "Assets/EchoesOfTheRift/Runtime/UI/PremiumCanvasUIFactory.cs",
    "Assets/EchoesOfTheRift/Runtime/UI/PremiumMainMenuCanvasView.cs",
    "Assets/EchoesOfTheRift/Runtime/UI/PremiumGameplayCanvasView.cs",
    "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs",
    "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs",
    "Assets/EchoesOfTheRift/Editor/UnityAndroidBuild.cs",
    "Assets/EchoesOfTheRift/Editor/MobileUrpProjectSetup.cs",
    "Assets/EchoesOfTheRift/Editor/MobileInputProjectSetup.cs",
    "Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs",
    "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs",
    "Assets/EchoesOfTheRift/Runtime/UI/MainMenuBackdropController.cs",
    "Assets/EchoesOfTheRift/Runtime/UI/OpeningCinematicController.cs",
    "Assets/EchoesOfTheRift/Input/PlayerControls.inputactions",
    "Documentation/TOOLCHAIN.md", "Documentation/PROJECT_STATUS.md",
    "Documentation/KNOWN_ISSUES.md", "Documentation/ACCEPTANCE_TRACKER.md",
    "Documentation/BUILD_HISTORY.md", "Documentation/CLOUD_BUILD_SETUP.md",
    "Documentation/ASSET_LICENSES.md", ".github/workflows/source-validation.yml",
)


def fail(message):
    print("ERROR: " + message, file=sys.stderr)
    raise SystemExit(1)


def main():
    missing = [name for name in REQUIRED_FILES if not (ROOT / name).is_file()]
    if missing:
        fail("Missing required files: " + ", ".join(missing))

    version = (ROOT / "ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8")
    if "m_EditorVersion: " + EXPECTED_EDITOR not in version:
        fail("ProjectVersion.txt does not match the pinned Unity Editor.")

    manifest = json.loads((ROOT / "Packages/manifest.json").read_text(encoding="utf-8"))
    dependencies = manifest.get("dependencies", {})
    for package, expected in EXPECTED_PACKAGES.items():
        if dependencies.get(package) != expected:
            fail(package + " must be pinned to " + expected)

    actions = json.loads(
        (ROOT / "Assets/EchoesOfTheRift/Input/PlayerControls.inputactions").read_text(encoding="utf-8")
    )
    gameplay = next((item for item in actions.get("maps", []) if item["name"] == "Gameplay"), None)
    if gameplay is None:
        fail("Gameplay action map is missing.")
    action_names = {item["name"] for item in gameplay.get("actions", [])}
    required_actions = {
        "Move", "Look", "Jump", "Sprint", "LightAttack", "HeavyAttack",
        "Dodge", "Block", "Transform", "Ability", "SecondaryAbility", "CycleAbility", "Interact", "LockOn"
    }
    if not required_actions.issubset(action_names):
        fail("Gameplay action map is missing required actions.")

    for source in (ROOT / "Assets/EchoesOfTheRift/Runtime").rglob("*.cs"):
        if "using UnityEditor" in source.read_text(encoding="utf-8"):
            fail("UnityEditor namespace found in runtime source: " + str(source.relative_to(ROOT)))

    damage_info = (ROOT / "Assets/EchoesOfTheRift/Runtime/Combat/DamageInfo.cs").read_text(encoding="utf-8")
    combat_health = (ROOT / "Assets/EchoesOfTheRift/Runtime/Combat/CombatHealth.cs").read_text(encoding="utf-8")
    if "GameObject Source" not in damage_info or "LastDamageInstigator = damage.Source" not in combat_health:
        fail("DamageInfo.Source and CombatHealth attribution are inconsistent.")

    equipment = (ROOT / "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerEquipment.cs").read_text(encoding="utf-8")
    if "TryUnlockWeapon" not in equipment or "TryUpgradeEquippedWeapon" not in equipment:
        fail("Weapon progression API is missing.")
    if "TryEquipArmour" not in equipment or "SetEquipmentDamageMultiplier" not in equipment:
        fail("Armour equipment stats are not connected to combat health.")

    save_data = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/GameSaveData.cs").read_text(encoding="utf-8")
    save_service = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/SaveService.cs").read_text(encoding="utf-8")
    if "schemaVersion = 8" not in save_data or "CurrentSchemaVersion = 8" not in save_service:
        fail("Save schema and migration paths are inconsistent.")
    graphics_settings = (ROOT / "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs").read_text(encoding="utf-8")
    for setting in (
            "QualitySettings.globalTextureMipmapLimit",
            "QualitySettings.softParticles",
            "GraphicsSettings.currentRenderPipeline",
            "activeUrp.renderScale = renderScale",
            "SetShadowDistance",
            "SetLodDetailScale",
            "SetShadowsEnabled"):
        if setting not in graphics_settings:
            fail("Mobile graphics setting is not connected to runtime quality settings: " + setting)
    ui_assembly = json.loads((ROOT / "Assets/EchoesOfTheRift/Runtime/EchoesOfTheRift.Runtime.asmdef").read_text(encoding="utf-8"))
    if "UnityEngine.UI" not in ui_assembly.get("references", []):
        fail("Premium Canvas UI requires the Unity UI assembly reference.")
    if "Unity.TextMeshPro" not in ui_assembly.get("references", []):
        fail("Premium Canvas UI requires the direct Unity TextMeshPro assembly reference.")
    ui_manifest = json.loads((ROOT / "Packages/manifest.json").read_text(encoding="utf-8"))
    if ui_manifest.get("dependencies", {}).get("com.unity.ugui") != "2.0.0":
        fail("Unity uGUI package must be pinned to 2.0.0 for the premium Canvas UI.")

    tmp_setup = (ROOT / "Assets/EchoesOfTheRift/Editor/PremiumUiProjectSetup.cs").read_text(encoding="utf-8")
    if ("TMP Essential Resources.unitypackage" not in tmp_setup or
            "AssetDatabase.ImportPackage" not in tmp_setup or
            "EnsureTextMeshProResources" not in tmp_setup):
        fail("Unity Editor scene generation must import TMP Essential Resources before building Canvas scenes.")

    ui_factory = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PremiumCanvasUIFactory.cs").read_text(encoding="utf-8")
    if ("RenderMode.ScreenSpaceOverlay" not in ui_factory or
            "CanvasScaler.ScaleMode.ScaleWithScreenSize" not in ui_factory or
            "InputSystemUIInputModule" not in ui_factory or
            "RTLTextMeshPro" not in ui_factory or "Screen.safeArea" not in ui_factory):
        fail("Premium Canvas factory is missing a required responsive, RTL, or Input System UI contract.")

    premium_menu = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PremiumMainMenuCanvasView.cs").read_text(encoding="utf-8")
    premium_hud = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PremiumGameplayCanvasView.cs").read_text(encoding="utf-8")
    premium_opening = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PremiumOpeningCinematicCanvasView.cs").read_text(encoding="utf-8")
    opening_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/OpeningCinematicController.cs").read_text(encoding="utf-8")
    menu_builder = (ROOT / "Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs").read_text(encoding="utf-8")
    for required in ("cinematic.SequenceElapsed", "cinematic.HasLoadError",
                     "cinematic.IsLoading", "cinematic.LoadError", "SkipIntro",
                     "RetryLoading", "ApplySafeArea",
                     "captionPanel.SetActive(!loading && !error && !completing)",
                     "skipButton.gameObject.SetActive(!loading && !error && !completing)",
                     "loadingPanel.SetActive(loading && !error)",
                     "errorPanel.SetActive(error && !loading)"):
        if required not in premium_opening:
            fail("Premium opening cinematic Canvas is missing required behaviour: " + required)
    if ("PremiumOpeningCinematicCanvasView.IsActive" not in opening_controller or
            "AddComponent<PremiumOpeningCinematicCanvasView>()" not in menu_builder or
            ".Configure(cinematic)" not in menu_builder):
        fail("Opening cinematic still uses legacy GUI or is not wired to the Canvas.")
    premium_diagnostics = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PremiumDiagnosticsCanvasView.cs").read_text(encoding="utf-8")
    diagnostics_source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs").read_text(encoding="utf-8")
    validation_scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
    for required in ("diagnostics.DisplayedFps", "diagnostics.DisplayedFrameMilliseconds",
                     "diagnostics.AllocatedMemoryBytes", "diagnostics.ReservedMemoryBytes",
                     "diagnostics.ActiveEnemies", "diagnostics.ActiveBosses",
                     "diagnostics.ActiveParticleSystems", "diagnostics.IsRegionLoading",
                     "diagnostics?.SetVisible(false)"):
        if required not in premium_diagnostics:
            fail("Premium diagnostics Canvas is missing live metrics: " + required)
    if ("PremiumDiagnosticsCanvasView.IsActive" not in diagnostics_source or
            "AddComponent<PremiumDiagnosticsCanvasView>()" not in validation_scene or
            "premiumDiagnostics.Configure(diagnostics)" not in validation_scene or
            '"Open Diagnostics"' not in premium_hud):
        fail("Premium diagnostics Canvas is not wired or legacy IMGUI is not suppressed.")
    for required in ("nextBossSearchAt = Time.unscaledTime + 1.5f",
                     "private readonly bool[] touchPressed = new bool[11]",
                     "touchPressed[10] = mobileInput.IsInteractHeld"):
        if required not in premium_hud:
            fail("Premium gameplay HUD is missing mobile-performance contract: " + required)
    if ("bool[] pressed =" in premium_hud or
            "pressed[i]" in premium_hud or
            "bool isPressed = touchPressed[i];" not in premium_hud):
        fail("Premium gameplay HUD must read the reusable touchPressed array without allocating or referencing stale state.")
    premium_inventory_journal = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PremiumInventoryJournalCanvasView.cs").read_text(encoding="utf-8")
    inventory_overlay = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PlayerInventoryOverlay.cs").read_text(encoding="utf-8")
    journal_overlay = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/QuestJournalOverlay.cs").read_text(encoding="utf-8")
    premium_world_map = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PremiumWorldMapCanvasView.cs").read_text(encoding="utf-8")
    world_map_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldMapController.cs").read_text(encoding="utf-8")
    premium_commerce = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PremiumCraftingShopCanvasView.cs").read_text(encoding="utf-8")
    crafting_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/Crafting/PlayerCraftingController.cs").read_text(encoding="utf-8")
    shop_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/Shops/PlayerEquipmentShopController.cs").read_text(encoding="utf-8")
    for required in ("crafting.Recipes", "crafting.CanCraft(recipe", "crafting.TryCraft(recipe)",
                     "shop.StockItemIds", "shop.TryPurchaseStockItem(itemId, price)",
                     "shop.TryPurchaseOrEquipWeapon(weapon.WeaponId)",
                     "shop.TryPurchaseOrEquipArmour(armour.ArmourId)",
                     "shop.TryUpgradeEquippedWeaponInShop()", "transactionInProgress",
                     "RunTransaction", "shop.InventoryData.Currency >= weapon.UnlockCost",
                     "shop.InventoryData.Currency >= armour.UnlockCost", "ScrollRect",
                     "ContentSizeFitter"):
        if required not in premium_commerce:
            fail("Premium crafting/shop Canvas is missing required behaviour: " + required)
    if "Time.unscaledTime + 0.4f" in premium_commerce:
        fail("Premium commerce Canvas must not rebuild its scroll lists on a recurring timer.")
        if required not in premium_commerce:
            fail("Premium crafting/shop Canvas is missing required behaviour: " + required)
    if ("PremiumCraftingShopCanvasView.IsActive" not in crafting_controller or
            "PremiumCraftingShopCanvasView.IsActive" not in shop_controller or
            "AddComponent<PremiumCraftingShopCanvasView>()" not in validation_scene):
        fail("Premium crafting/shop Canvas is not wired or legacy IMGUI is not suppressed.")
    for required in ("worldMap.Discovery.IsDiscovered",
                     "worldMap.Discovery.IsLocationDiscovered",
                     "worldMap.TryFastTravel(locationId)",
                     "worldMap.OpenMapForRegion(regionId)",
                     "ScrollRect", "VerticalLayoutGroup", "ContentSizeFitter",
                     "ApplySafeArea"):
        if required not in premium_world_map:
            fail("Premium world map Canvas is missing required behaviour: " + required)
    if ("PremiumWorldMapCanvasView.IsActive" not in world_map_controller or
            "AddComponent<PremiumWorldMapCanvasView>()" not in validation_scene or
            "premiumMap.Configure(worldMap)" not in validation_scene):
        fail("Premium world map Canvas is not connected or legacy IMGUI is not suppressed.")
    for required in ("ScrollRect", "VerticalLayoutGroup", "ContentSizeFitter",
                     "InventoryChanged", "ProgressChanged", "UseItemFromUI",
                     "GetJournalLines()", "ApplySafeArea"):
        if required not in premium_inventory_journal:
            fail("Premium inventory/journal Canvas is missing required behaviour: " + required)
    if ("PremiumInventoryJournalCanvasView.IsActive" not in inventory_overlay or
            "PremiumInventoryJournalCanvasView.IsActive" not in journal_overlay):
        fail("Legacy inventory/journal IMGUI must be suppressed when the premium Canvas is active.")
    if ("AddComponent<PremiumInventoryJournalCanvasView>()" not in validation_scene or
            "Configure(inventory, inventoryOverlay, questLog, questJournal)" not in validation_scene):
        fail("Validation scene does not wire the premium inventory and journal Canvas.")
    if ("UiRequestNewGame" not in premium_menu or "UiRequestContinue" not in premium_menu or
            "HasValidSaveInSlot" not in premium_menu):
        fail("Premium main menu is not wired to the save-slot game flows.")
    for required in ("health.CurrentHealth", "energy.Current", "stamina.Current",
                     "questLog.CurrentObjectiveLine", "dialogue?.AcceptQuest()",
                     "trackedBoss.HealthFraction", "interactor.CurrentPrompt"):
        if required not in premium_hud:
            fail("Premium gameplay HUD is missing live gameplay data binding: " + required)

    # Every retained legacy IMGUI screen must hand off before doing any GUI work.
    legacy_gui_guards = {
            "Assets/EchoesOfTheRift/Runtime/UI/OpeningCinematicController.cs": "if (PremiumOpeningCinematicCanvasView.IsActive) return;",
            "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs": "if (PremiumMainMenuCanvasView.IsActive) return;",
            "Assets/EchoesOfTheRift/Runtime/UI/BasicGameplayHUD.cs": "if (PremiumGameplayCanvasView.IsActive) return;",
            "Assets/EchoesOfTheRift/Runtime/UI/MobileTouchControlsOverlay.cs": "if (PremiumGameplayCanvasView.IsActive) return;",
            "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs": "if (PremiumMainMenuCanvasView.IsActive || PremiumGameplayCanvasView.IsActive) return;",
            "Assets/EchoesOfTheRift/Runtime/UI/PlayerInventoryOverlay.cs": "if (PremiumInventoryJournalCanvasView.IsActive) return;",
            "Assets/EchoesOfTheRift/Runtime/UI/QuestJournalOverlay.cs": "if (PremiumInventoryJournalCanvasView.IsActive) return;",
            "Assets/EchoesOfTheRift/Runtime/World/WorldMapController.cs": "if (PremiumWorldMapCanvasView.IsActive) return;",
            "Assets/EchoesOfTheRift/Runtime/Crafting/PlayerCraftingController.cs": "if (PremiumCraftingShopCanvasView.IsActive || !isOpen) return;",
            "Assets/EchoesOfTheRift/Runtime/Shops/PlayerEquipmentShopController.cs": "if (PremiumCraftingShopCanvasView.IsActive || !isOpen) return;",
            "Assets/EchoesOfTheRift/Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs": "if (PremiumDiagnosticsCanvasView.IsActive) return;"
    }
    for relative_path, expected_guard in legacy_gui_guards.items():
        source = (ROOT / relative_path).read_text(encoding="utf-8")
        on_gui_marker = "private void OnGUI()"
        if on_gui_marker not in source:
            fail("Expected legacy IMGUI hook is missing: " + relative_path)
        on_gui_body = source.split(on_gui_marker, 1)[1]
        opening_brace = on_gui_body.find("{")
        if opening_brace < 0:
            fail("Malformed OnGUI method: " + relative_path)
        first_statement = on_gui_body[opening_brace + 1:].lstrip().splitlines()[0].strip()
        if first_statement != expected_guard:
            fail("Legacy IMGUI screen must immediately hand off to its Canvas view: " + relative_path)

        runtime_asmdef = json.loads((ROOT / "Assets/EchoesOfTheRift/Runtime/EchoesOfTheRift.Runtime.asmdef").read_text(encoding="utf-8"))
    if "Unity.RenderPipelines.Universal.Runtime" not in runtime_asmdef.get("references", []):
        fail("Runtime assembly must explicitly reference the pinned URP runtime assembly.")

    boss_source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs").read_text(encoding="utf-8")
    boss_projectile_tests = (ROOT / "Assets/EchoesOfTheRift/Tests/PlayMode/RuntimeObjectPoolPlayModeTests.cs").read_text(encoding="utf-8")
    if ("projectile.GetComponent<BossRiftProjectile>()" not in boss_source or
            "if (flight == null)" not in boss_source or
            "projectile.AddComponent<BossRiftProjectile>().Configure" in boss_source or
            "ReusedPrimitive_ReusesItsBossProjectileComponent" not in boss_projectile_tests):
        fail("Pooled boss projectile must reuse its runtime component and have a PlayMode regression test.")

    pooling = (ROOT / "Assets/EchoesOfTheRift/Runtime/Pooling/RuntimeObjectPool.cs").read_text(encoding="utf-8")
    for requirement in (
            "MaximumRetainedPerPrefab = 16",
            "DontDestroyOnLoad(root)",
            "ParticleSystemStopBehavior.StopEmittingAndClear",
            "audioSources[index].Stop()",
            "GetLeaseId(item) == lease"):
        if requirement not in pooling:
            fail("Runtime pooling contract is missing: " + requirement)
    world_state = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldPersistentState.cs").read_text(encoding="utf-8")
    player_save = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/PlayerSaveController.cs").read_text(encoding="utf-8")
    if ("openedCacheIds" not in world_state or "activatedMechanismIds" not in world_state or
            "destroyedObjectIds" not in world_state or "collectedWorldDropIds" not in world_state or
            "worldPersistentState?.Capture(data)" not in player_save):
        fail("Persistent world interactions are not connected to player saves.")

    stamina = (ROOT / "Assets/EchoesOfTheRift/Runtime/Combat/StaminaResource.cs").read_text(encoding="utf-8")
    player_motor = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/ThirdPersonPlayerMotor.cs").read_text(encoding="utf-8")
    player_combat = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
    save_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/PlayerSaveController.cs").read_text(encoding="utf-8")
    stamina_hud = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/BasicGameplayHUD.cs").read_text(encoding="utf-8")
    if "TrySpend(float amount)" not in stamina or "regenerationDelaySeconds" not in stamina:
        fail("Stamina spend/regeneration service is missing.")
    if "sprintStaminaPerSecond" not in player_motor or "jumpStaminaCost" not in player_motor:
        fail("Sprint and jump stamina costs are not connected.")
    if "heavyAttackStaminaCost" not in player_combat or "dodgeStaminaCost" not in player_combat or "blockStaminaPerSecond" not in player_combat:
        fail("Combat stamina costs are not connected.")
    if "stamina.SetCurrent(data.stamina)" not in save_controller or "التحمل" not in stamina_hud:
        fail("Stamina save/load or HUD integration is missing.")

    combat = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
    attack_window = combat.split("private IEnumerator ApplyAttackWindow(", 1)[1].split("private void ApplyAttackDamage(", 1)[0]
    attack_query = combat.split("private void ApplyAttackDamage(", 1)[1].split("private int GetAttackStyleParameter()", 1)[0]
    attack_sequence = combat.split("private IEnumerator AttackSequence(", 1)[1].split("private IEnumerator ApplyAttackWindow(", 1)[0]
    if ("while (elapsed < duration)" not in attack_window or
            "yield return null" not in attack_window or
            "if (Time.timeScale > 0f)" not in attack_window or
            "hitTargets.Clear()" not in attack_window or
            "hitTargets.Clear()" in attack_query or
            "hitTargets.Contains(target)" not in attack_query or
            "hitTargets.Add(target)" not in attack_query):
        fail("Melee hit windows must sample across active frames and deduplicate targets for the complete swing.")
    if ("yield return ApplyAttackWindow(heavy, step, damageScale" not in attack_sequence or
            "else if (category == WeaponCategory.Bow)" not in attack_sequence or
            "ApplyAttackDamage(heavy, step, damageScale, 0f, reachMultiplier, heightOffset)" not in attack_sequence):
        fail("Melee active windows must not turn a bow shot into repeated projectiles.")
    weapon_definition = (ROOT / "Assets/EchoesOfTheRift/Runtime/Combat/WeaponDefinition.cs").read_text(encoding="utf-8")
    weapon_bootstrap = (ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs").read_text(encoding="utf-8")
    for required in ("LightActiveSeconds", "HeavyActiveSeconds", "ConfigureAttackTiming",
                     "ClampFinite(lightActiveDuration", "ClampFinite(heavyActiveDuration"):
        if required not in weapon_definition:
            fail("Weapon-specific attack timing data is missing: " + required)
    weapon_catalogue = weapon_bootstrap.split("internal static WeaponDefinition[] EnsureAllWeapons()", 1)[1].split(
        "private static WeaponDefinition EnsureWeapon(", 1
    )[0]
    for required in ("Weapon_SingleSword.asset", "Weapon_DualBlades.asset",
                     "Weapon_Greatsword.asset", "Weapon_Spear.asset",
                     "Weapon_Bow.asset", "Weapon_Energy.asset",
                     "lightActiveDuration:", "heavyActiveDuration:"):
        if required not in weapon_catalogue:
            fail("Weapon catalogue is missing a tuned attack timing profile: " + required)
    weapon_factory = weapon_bootstrap.split("private static WeaponDefinition EnsureWeapon(", 1)[1].split(
        "private static AbilityDefinition EnsureAbility(", 1
    )[0]
    if ("asset.ConfigureAttackTiming(" not in weapon_factory or
            "if (asset != null) return asset" in weapon_factory):
        fail("Weapon regeneration must refresh attack timing without overwriting existing weapon balance data.")
    if ("private const int MaxAttackOverlapColliders = 64" not in combat or
            "new Collider[MaxAttackOverlapColliders]" not in combat or
            "count >= overlapBuffer.Length && !overlapBufferSaturationReported" not in combat or
            "overlapBufferSaturationReported = true" not in combat or
            "Debug.LogWarning(" not in combat):
        fail("Player melee overlap queries must use a bounded 64-collider buffer and report saturation.")
    combat_playmode = (ROOT / "Assets/EchoesOfTheRift/Tests/PlayMode/PlayerCombatHitWindowPlayModeTests.cs").read_text(encoding="utf-8")
    for required in ("ActiveWindow_DetectsTargetEnteringTheHitVolumeAfterWindup",
                     "ActiveWindow_DeduplicatesMultipleCollidersForOneCharacter",
                     "SeparateAttackWindows_CanHitTheSameCharacterAgain",
                     "ActiveWindow_DoesNotDealDamageOrExpireWhilePaused",
                     "Physics.SyncTransforms()", "Time.timeScale = 0f", "Time.timeScale = 1f"):
        if required not in combat_playmode:
            fail("Unity PlayMode active-hit-window coverage is missing: " + required)

    enemy = (ROOT / "Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs").read_text(encoding="utf-8")
    if "GetThinkInterval(distanceSquared)" not in enemy or "farThinkInterval" not in enemy:
        fail("Enemy AI does not scale its think cadence by target distance.")
    enemy_movement = enemy.split("private void ApplyMovement()", 1)[1].split(
        "private void StopPursuit()", 1)[0]
    if ("ambushActivatedAt = Time.time" not in enemy or
            "Time.time - ambushActivatedAt < ambushBurstSeconds" not in enemy or
            "Mathf.Max(moveSpeed, ambushBurstSpeed)" not in enemy or
            "desiredMoveDirection * currentMoveSpeed" not in enemy_movement or
            "currentMoveSpeed = UsesAmbushBurst" not in enemy_movement):
        fail("Ambush archetype must execute its configured reveal burst through frame-based movement.")
    player_target_resolver = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerTargetResolver.cs").read_text(encoding="utf-8")
    enemy_think = enemy.split("private void Think()", 1)[1].split("private void ThinkRanged(", 1)[0]
    boss_source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs").read_text(encoding="utf-8")
    boss_resolve = boss_source.split("private void ResolveTarget()", 1)[1].split("private void Update()", 1)[0]
    player_resolve = player_target_resolver.split("public static Transform Resolve()", 1)[1].split("\n        }", 1)[0]
    if ("target = PlayerTargetResolver.Resolve()" not in enemy_think or
            "FindGameObjectWithTag" in enemy_think or
            "target = PlayerTargetResolver.Resolve()" not in boss_resolve or
            "FindGameObjectWithTag" in boss_resolve or
            "LookupRetrySeconds = 0.75f" not in player_target_resolver or
            "private static Transform cachedPlayer" not in player_target_resolver or
            "private static float nextLookupTime" not in player_target_resolver or
            "Time.time < nextLookupTime" not in player_resolve or
            'GameObject.FindGameObjectWithTag("Player")' not in player_resolve or
            "RuntimeInitializeLoadType.SubsystemRegistration" not in player_target_resolver or
            "cachedPlayer = null" not in player_target_resolver or
            "nextLookupTime = 0f" not in player_target_resolver):
        fail("Enemies and bosses must share a globally rate-limited, session-reset Player target resolver.")
    boss_update = boss_source.split("private void Update()", 1)[1].split(
        "private BossAttackPatternDefinition ChooseAttack(float distance)", 1)[0]
    boss_perform = boss_source.split("private IEnumerator PerformAttack(", 1)[1].split(
        "private void ExecuteMelee(", 1)[0]
    if ("public static void Invalidate(Transform stalePlayer)" not in player_target_resolver or
            "cachedPlayer != stalePlayer" not in player_target_resolver or
            "cachedHealth != null && cachedHealth.IsAlive" not in player_resolve or
            "playerHealth != null && playerHealth.IsAlive" not in player_resolve or
            "!target.gameObject.activeInHierarchy" not in enemy_think or
            "PlayerTargetResolver.Invalidate(staleTarget)" not in enemy_think or
            "target = null" not in enemy_think or
            "private CombatHealth targetHealth;" not in boss_source or
            "targetHealth = target.GetComponentInParent<CombatHealth>()" not in boss_resolve or
            "PlayerTargetResolver.Invalidate(staleTarget)" not in boss_resolve or
            "targetHealth == null || !targetHealth.IsAlive" not in boss_update or
            "targetHealth == null || !targetHealth.IsAlive" not in boss_perform):
        fail("Enemy and boss AI must discard dead/despawned Player references and share rate-limited respawn reacquisition.")
    if ("lineOfSightLayers" not in enemy or
            "HasClearLineOfSight(victim)" not in enemy or
            "!HasClearLineOfSight(targetHealth)" not in enemy or
            "IsWithinMeleeArc(victim)" not in enemy):
        fail("Enemy attacks are not guarded by line-of-sight and melee-facing checks.")
    enemy_telegraph = enemy.split("private void ResolveTelegraphedAttack()", 1)[1].split(
        "private Vector3 GetAttackOriginPosition()", 1)[0]
    if ("pendingAttackPoint = targetHealth.transform.position" not in enemy or
            "victim.transform.position - telegraphedPoint" not in enemy_telegraph or
            "warnedAreaOffset.sqrMagnitude > warnedAreaRadius * warnedAreaRadius" not in enemy_telegraph or
            "pendingAttackPoint = Vector3.zero" not in enemy):
        fail("Heavy/elite enemy attacks must snapshot their telegraph and miss after a successful dodge.")
    avoidance = enemy.split("private Vector3 ApplyObstacleAvoidance(", 1)[1].split("private bool IsBlockingObstacle(", 1)[0]
    blocker_filter = enemy.split("private bool IsBlockingObstacle(", 1)[1].split(
        "private void UpdateIdleBehaviour()", 1)[0]
    if ("obstacleLayers" not in avoidance or
            "obstacleProbeRadius" not in avoidance or
            "AvoidanceAngles" not in avoidance or
            "bestClearScore" not in avoidance or
            "bestFallbackClearance" not in avoidance or
            "lastAvoidanceDirection" not in avoidance or
            "targetLayers" in avoidance or
            "for (int index = 1; index < AvoidanceAngles.Length; index++)" not in avoidance or
            "Vector3.Dot(candidate, direction)" not in avoidance or
            "Vector3.Dot(candidate, lastAvoidanceDirection)" not in avoidance or
            "candidateTransform.IsChildOf(transform)" not in blocker_filter or
            "transform.IsChildOf(candidateTransform)" not in blocker_filter or
            "candidate.GetComponentInParent<CombatHealth>() == null" not in blocker_filter):
        fail("Enemy obstacle avoidance must use scored multi-angle probes and ignore self/character colliders.")
    blocker = enemy.split("private bool IsBlockingObstacle(", 1)[1].split("private void UpdateIdleBehaviour(", 1)[0]
    if ("candidateTransform.IsChildOf(transform)" not in blocker or
            "GetComponentInParent<CombatHealth>() == null" not in blocker):
        fail("Enemy navigation must ignore its own colliders and character targets.")
    ranged_ai = enemy.split("private void ThinkRanged(", 1)[1].split("private void ResolveTelegraphedAttack(", 1)[0]
    if ("ApplyObstacleAvoidance(retreat.normalized)" not in ranged_ai or
            "ApplyObstacleAvoidance(strafe.normalized)" not in ranged_ai):
        fail("Ranged enemies must respect obstacles when retreating and strafing.")

    boss_choose = boss_source.split("private BossAttackPatternDefinition ChooseAttack(float distance)", 1)[1].split(
        "private IEnumerator PerformAttack(", 1)[0]
    if ("BossAttackPatternDefinition repeatedFallback = null" not in boss_choose or
            "candidate.AttackId != lastAttackId" not in boss_choose or
            "return repeatedFallback" not in boss_choose or
            "lastAttackId = attack.AttackId" not in boss_source):
        fail("Boss AI must prefer a different valid attack and retain a fallback when only one pattern is available.")

    atmosphere = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldAtmosphereController.cs").read_text(encoding="utf-8")
    if "EvaluateDaylight(timeOfDay)" not in atmosphere or "2f * Mathf.PI" not in atmosphere:
        fail("World day/night lighting curve is missing the sunrise/noon/sunset cycle.")

    discovery = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldDiscoveryState.cs").read_text(encoding="utf-8")
    map_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldMapController.cs").read_text(encoding="utf-8")
    region_loader = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldRegionLoader.cs").read_text(encoding="utf-8")
    if "discoveredLocationIds" not in discovery or "data.discoveredLocationIds" not in discovery:
        fail("Discovered map locations are not persisted.")
    if "discoveryState.IsLocationDiscovered(locationId)" not in map_controller:
        fail("Fast travel is not gated by shrine discovery.")
    if "LoadRegionAt" not in region_loader or "overridePosition.Value" not in region_loader:
        fail("Fast travel does not load its authored shrine destination.")
    map_definition = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldMapLocationDefinition.cs").read_text(encoding="utf-8")
    for location_kind in ("Cave", "Dungeon", "Secret"):
        if location_kind not in map_definition or "MapLocationKind." + location_kind not in map_controller:
            fail("World map does not support exploration type: " + location_kind)
    catalogue = (ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs").read_text(encoding="utf-8")
    required_sites = ("loc.verdant.rootbound_cavern", "loc.ember.obsidian_mine",
        "loc.frost.blueglass_cavern", "loc.mire.drowned_chapel", "loc.citadel.ashen_archive")
    if any(site not in catalogue for site in required_sites):
        fail("One or more regional cave/dungeon landmarks are missing.")
    item_definition = (ROOT / "Assets/EchoesOfTheRift/Runtime/Inventory/InventoryItemDefinition.cs").read_text(encoding="utf-8")
    if "DisplayNameArabic" not in item_definition or "DisplayNameEnglish" not in item_definition:
        fail("Inventory items must expose both localized display names to content generators.")
    region_builder = (ROOT / "Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs").read_text(encoding="utf-8")
    if ("GeneratedRecipeVersion" not in region_builder or
            "NeedsRegionSceneBuild(path)" not in region_builder or
            "hasOurMarker && !hasCurrentVersion" not in region_builder or
            "Never replace a hand-authored scene" not in region_builder):
        fail("Region scene generation must be versioned and preserve manually authored scenes.")
    for required in ("CreateRegionalEncounters(region)", "CreateRegionalResources(region, items, accent, flora)",
                     "CreateRegionalDeposit(region, items, stone)", "CreateRegionalHazard(region, accent)",
                     "CreatePointOfInterest(location"):
        if required not in region_builder:
            fail("Regional scene content is missing: " + required)
    village_sites = ("loc.verdant.willowhaven", "loc.ember.ashfall_camp",
        "loc.frost.frostholm_refuge", "loc.mire.reedwater_landing", "loc.citadel.last_vigil")
    if any(site not in catalogue for site in village_sites):
        fail("One or more regional village discovery sites are missing.")
    for service in ("CreateVillageSettlement(location, stone, shrineMaterial, flora, storyNpcs)",
                    "CampfireRestInteractable", "CraftingStationInteractable", "ShopkeeperInteractable"):
        if service not in region_builder:
            fail("Regional village hub is missing an interaction service: " + service)
    hazard_runtime = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/EnvironmentalHazard.cs").read_text(encoding="utf-8")
    if "CompareTag(\"Player\")" not in hazard_runtime or "damageInterval = Mathf.Max(0.1f, interval)" not in hazard_runtime:
        fail("Regional environmental hazards must be tuned and player-only.")
    if "GameObject.FindGameObjectWithTag(\"Player\")" not in (ROOT / "Assets/EchoesOfTheRift/Runtime/World/DestructibleWorldObject.cs").read_text(encoding="utf-8"):
        fail("Region deposits cannot resolve the persistent player world-state service.")
    quest_catalogue = (ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs").read_text(encoding="utf-8")
    for quest_id in ("quest.ember.ashen_forge", "quest.frost.blueglass_cavern",
                     "quest.mire.drowned_chapel", "quest.citadel.void_vault"):
        if quest_id not in quest_catalogue:
            fail("A regional quest definition is missing: " + quest_id)
    if "additionalQuestSignalId" not in (ROOT / "Assets/EchoesOfTheRift/Runtime/World/ResourceNodeInteractable.cs").read_text(encoding="utf-8"):
        fail("Regional resource nodes cannot publish scoped quest signals.")
    if "public bool IsActive(string questId)" not in (ROOT / "Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs").read_text(encoding="utf-8"):
        fail("Quest dialogue must distinguish active and completed quests.")
    atmosphere_runtime = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldAtmosphereController.cs").read_text(encoding="utf-8")
    if ("ConfigureWeatherParticles" not in atmosphere_runtime or
            "ConfigureWeatherParticles(new[]" not in region_builder or
            "CreateRegionalWeatherParticles(region)" not in region_builder):
        fail("Regional weather particle systems are not bound to the atmosphere controller.")
    for weather in ("WorldWeather.VolcanicAsh", "WorldWeather.Snow", "WorldWeather.RiftStorm"):
        if weather not in region_builder:
            fail("A regional weather particle profile is missing: " + weather)
    if "CreateBossArena(region, stone, accent)" not in region_builder or "CreateArenaRing(" not in region_builder:
        fail("Regional bosses are missing their dedicated graybox arena generation.")

    lock_on = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/LockOnTargeting.cs").read_text(encoding="utf-8")
    combat_source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
    combat_health = (ROOT / "Assets/EchoesOfTheRift/Runtime/Combat/CombatHealth.cs").read_text(encoding="utf-8")
    camera_source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Camera/OrbitCameraRig.cs").read_text(encoding="utf-8")
    if "ConsumeLockOnPressed" not in lock_on or "SetLockTarget" not in camera_source or "SetLockedTarget" not in combat_source:
        fail("Target-lock input, camera and combat integration are incomplete.")
    if "PerfectParried" not in combat_health or "ApplyStagger" not in combat_source:
        fail("Perfect-parry reward and stagger integration are missing.")

    if "BufferAttack(true)" not in combat_source or "TryStartBufferedAttack()" not in combat_source:
        fail("Combat input buffering is missing.")
    if "GetMaximumComboSteps()" not in combat_source or 'SetIntegerAnimationParameter("WeaponCategory"' not in combat_source:
        fail("Weapon-specific combo metadata is missing.")

    settings = (ROOT / "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs").read_text(encoding="utf-8")
    mobile_input = (ROOT / "Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs").read_text(encoding="utf-8")
    if "Application.targetFrameRate" not in settings or "QualitySettings.shadowDistance" not in settings:
        fail("Android quality and frame-rate settings are not applied.")
    if "SetControlPreferences" not in settings or "leftHandedLayout" not in mobile_input:
        fail("Mobile control preferences are not connected.")

    camera_rig = (ROOT / "Assets/EchoesOfTheRift/Runtime/Camera/OrbitCameraRig.cs").read_text(encoding="utf-8")
    if "ConsumeZoomDelta" not in mobile_input or "minimumDistance" not in camera_rig or "maximumDistance" not in camera_rig:
        fail("Two-finger camera pinch zoom is not connected or bounded.")
    touch_overlay = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MobileTouchControlsOverlay.cs").read_text(encoding="utf-8")
    if 'radius, touchInput.IsBlockHeld' not in touch_overlay:
        fail("Guard control does not show its held state.")
    audio_source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Settings/AudioChannelSource.cs").read_text(encoding="utf-8")
    if "AudioLevelsChanged" not in settings or "VolumeFor" not in settings or "VolumeFor(channel)" not in audio_source:
        fail("Separate audio channel levels are unavailable.")

    urp_setup = (ROOT / "Assets/EchoesOfTheRift/Editor/MobileUrpProjectSetup.cs").read_text(encoding="utf-8")
    android_build = (ROOT / "Assets/EchoesOfTheRift/Editor/UnityAndroidBuild.cs").read_text(encoding="utf-8")
    if "GraphicsSettings.defaultRenderPipeline = asset" not in urp_setup or "ValidateActivePipeline" not in android_build:
        fail("Android build does not enforce the URP render pipeline.")

    boss_brain = (ROOT / "Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs").read_text(encoding="utf-8")
    discovery_trigger = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldMapDiscoveryTrigger.cs").read_text(encoding="utf-8")
    treasure_cache = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/TreasureCache.cs").read_text(encoding="utf-8")
    if "UnityEngine.Random.Range(0, attacks.Length)" not in boss_brain:
        fail("Boss attack random selection must explicitly use UnityEngine.Random.")
    boss_attack = boss_brain.split("private IEnumerator PerformAttack(", 1)[1].split(
        "private void ExecuteShockwave(", 1
    )[0]
    boss_melee = boss_brain.split(
        "private void ExecuteMelee(BossAttackPatternDefinition attack, float multiplier,", 1
    )[1].split("private void ExecuteShockwave(", 1)[0]
    boss_projectile_attack = boss_brain.split(
        "private void ExecuteProjectile(BossAttackPatternDefinition attack, float multiplier,", 1
    )[1].split("private void MoveTowards(", 1)[0]
    boss_telegraph_tests = (ROOT / "tests/test_boss_telegraph_accuracy.py").read_text(encoding="utf-8")
    if ("ExecuteMelee(attack, multiplier, targetPoint)" not in boss_attack or
            "ExecuteProjectile(attack, multiplier, targetPoint)" not in boss_attack or
            "target.position - telegraphedTargetPoint" not in boss_melee or
            "targetOffsetFromTelegraph.sqrMagnitude > telegraphRadius * telegraphRadius" not in boss_melee or
            "Vector3 aimPoint = telegraphedTargetPoint + Vector3.up" not in boss_projectile_attack or
            "target.position" in boss_projectile_attack or
            "BossTelegraphAccuracyTests" not in boss_telegraph_tests):
        fail("Boss melee and projectile damage must use the telegraphed target snapshot.")
    if "using EchoesOfTheRift.Quests;" not in discovery_trigger or "QuestSignalBus.Publish(" not in discovery_trigger:
        fail("World discovery trigger must import the QuestSignalBus namespace.")
    if "using EchoesOfTheRift.Localization;" not in treasure_cache or "GameLocale.Text(" not in treasure_cache:
        fail("Treasure cache must import the GameLocale namespace.")

    mobile_touch_input = (ROOT / "Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs").read_text(encoding="utf-8")
    if "using UnityEngine.InputSystem.Controls;" not in mobile_touch_input or "ProcessTouch(TouchControl touch)" not in mobile_touch_input:
        fail("Mobile touch routing must import TouchControl from UnityEngine.InputSystem.Controls.")

    mobile_input_setup = (ROOT / "Assets/EchoesOfTheRift/Editor/MobileInputProjectSetup.cs").read_text(encoding="utf-8")
    cloud_preexport = (ROOT / "Assets/Editor/CloudBuildPreExport.cs").read_text(encoding="utf-8")
    if 'ActiveInputHandlerProperty = "activeInputHandler"' not in mobile_input_setup or "InputSystemOnly = 1" not in mobile_input_setup:
        fail("The new Input System is not explicitly selected in Player Settings.")
    if "BuildProfile.GetActiveBuildProfile()" not in mobile_input_setup or "s_GlobalPlayerSettings" not in mobile_input_setup:
        fail("Input handling must cover both global Player Settings and the active Build Profile.")
    if "MobileInputProjectSetup.EnsureConfigured()" not in cloud_preexport or "MobileInputProjectSetup.ValidateActiveInputHandler()" not in cloud_preexport:
        fail("Unity Build Automation must configure and validate the active input backend.")

    legacy_input_api = re.compile(
        r"\b(?:UnityEngine\.)?Input\.(?:GetAxis(?:Raw)?|GetButton(?:Down|Up)?|"
        r"GetKey(?:Down|Up)?|GetMouseButton(?:Down|Up)?|GetTouch|GetJoystickNames|"
        r"touches|mousePosition|acceleration|anyKey(?:Down)?|inputString|multiTouchEnabled)\b"
    )
    for source in (ROOT / "Assets/EchoesOfTheRift/Runtime").rglob("*.cs"):
        if legacy_input_api.search(source.read_text(encoding="utf-8")):
            fail("Legacy Input Manager API found in runtime source: " + str(source.relative_to(ROOT)))

    diagnostics = (ROOT / "Assets/EchoesOfTheRift/Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs").read_text(encoding="utf-8")
    if "Profiler.GetTotalAllocatedMemoryLong" not in diagnostics or "GetTotalReservedMemoryLong" not in diagnostics:
        fail("Performance diagnostics are missing memory measurements.")
    if "FindObjectsByType<EnemyBrain>" not in diagnostics or "FindObjectsByType<BossBrain>" not in diagnostics:
        fail("Performance diagnostics are missing active AI counts.")
    if "WorldRegionLoader" not in diagnostics or "unscaledDeltaTime" not in diagnostics:
        fail("Performance diagnostics are missing streaming or frame-time measurements.")

    touch_overlay = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MobileTouchControlsOverlay.cs").read_text(encoding="utf-8")
    if "LogicalToScreenPoint" not in touch_overlay or "IsLeftHandedLayout" not in touch_overlay:
        fail("Visible mobile controls do not follow the configured touch layout.")
    if "settings.IsPaused" not in touch_overlay or "worldMap.IsOpen" not in touch_overlay:
        fail("Mobile controls are not hidden while menus are open.")

    menu_builder = (ROOT / "Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs").read_text(encoding="utf-8")
    menu_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs").read_text(encoding="utf-8")
    build_script = (ROOT / "Assets/EchoesOfTheRift/Editor/UnityAndroidBuild.cs").read_text(encoding="utf-8")
    if "SetBuildSceneOrder" not in menu_builder or "ValidationSceneBuilder.Generate()" not in menu_builder:
        fail("Startup scene generation is not wired to the playable validation scene.")
    if "ContinueGame" not in menu_controller or "StartNewGame" not in menu_controller:
        fail("Main menu does not provide continue and new-game flows.")
    if "MainMenuSceneBuilder.EnsureGenerated()" not in build_script:
        fail("Android build does not ensure a startup menu scene.")

    menu_backdrop = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MainMenuBackdropController.cs").read_text(encoding="utf-8")
    menu_builder = (ROOT / "Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs").read_text(encoding="utf-8")
    if "Rotating Rift Portal" not in menu_backdrop or "ProceduralStickWarrior" not in menu_builder:
        fail("Main menu is missing its generated 3D hero or Rift backdrop.")
    if "LoadSceneAfterTransition" not in menu_controller or "entranceDuration" not in menu_controller:
        fail("Main menu cinematic entrance and smooth scene transition are missing.")

    intro = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/OpeningCinematicController.cs").read_text(encoding="utf-8")
    menu_builder = (ROOT / "Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs").read_text(encoding="utf-8")
    menu_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs").read_text(encoding="utf-8")
    if "Skip Intro" not in intro or "Touchscreen.current" not in intro or "OpeningCinematic" not in menu_builder:
        fail("Skippable opening cinematic is missing touch skip or generated scene integration.")
    if "LoadSceneWithTransition(openingSceneName)" not in menu_controller:
        fail("New Game does not enter the opening cinematic.")

    save_service = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/SaveService.cs").read_text(encoding="utf-8")
    menu_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs").read_text(encoding="utf-8")
    if "SaveSlotCount = 3" not in save_service or "SelectSlot" not in save_service:
        fail("Three-slot save management is missing.")
    if "TryLoadSlot" not in save_service or "HasValidSaveInSlot" not in save_service:
        fail("Slot-specific save loading and validation are missing.")
    if "DeleteSaveInSlot(selectedSaveSlot" not in menu_controller or "DrawOverwriteConfirmation" not in menu_controller:
        fail("New Game could erase progress without slot-specific confirmation.")

    inventory = (ROOT / "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerInventory.cs").read_text(encoding="utf-8")
    crafting = (ROOT / "Assets/EchoesOfTheRift/Runtime/Crafting/PlayerCraftingController.cs").read_text(encoding="utf-8")
    scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
    if "CanAddItem" not in inventory or "if (!CanAddItem(itemId, amount)) return false;" not in inventory:
        fail("Inventory capacity validation is not transactional.")
    if "TryRemoveItem" not in crafting or "TryAddItem" not in crafting or "SaveNow" not in crafting:
        fail("Crafting must consume materials, create an output and save the result.")
    if "CreateCraftingStation" not in scene or "CreateResourceNode" not in scene:
        fail("Validation scene lacks gatherable resources and a crafting station.")

    inventory_overlay = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PlayerInventoryOverlay.cs").read_text(encoding="utf-8")
    if "TryUseItem" not in inventory_overlay or "GetItemDefinition" not in inventory_overlay:
        fail("Inventory panel cannot display and use consumables.")
    if "CloseInventory" not in inventory_overlay or "Time.timeScale = 0f" not in inventory_overlay:
        fail("Inventory panel must pause gameplay and expose a close path.")

    shop = (ROOT / "Assets/EchoesOfTheRift/Runtime/Shops/PlayerEquipmentShopController.cs").read_text(encoding="utf-8")
    shopkeeper = (ROOT / "Assets/EchoesOfTheRift/Runtime/Shops/ShopkeeperInteractable.cs").read_text(encoding="utf-8")
    equipment = (ROOT / "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerEquipment.cs").read_text(encoding="utf-8")
    if "TryUnlockWeapon" not in shop or "TryUpgradeEquippedWeapon" not in shop or "TryUnlockArmour" not in shop:
        fail("Blacksmith purchases and upgrade actions are incomplete.")
    if "TrySpendCurrency" not in shop or "TryAddItem" not in shop:
        fail("Herbalist/trader purchases do not use inventory transactions.")
    if "ShopkeeperInteractable" not in shopkeeper or "TryUnlockArmour" not in equipment:
        fail("World shopkeeper interaction or gear service is missing.")

    quest_definition = (ROOT / "Assets/EchoesOfTheRift/Runtime/Quests/QuestDefinition.cs").read_text(encoding="utf-8")
    quest_log = (ROOT / "Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs").read_text(encoding="utf-8")
    save_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/PlayerSaveController.cs").read_text(encoding="utf-8")
    quest_data = (ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs").read_text(encoding="utf-8")
    scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
    if "CurrencyReward" not in quest_definition or "DisplayTitle" not in quest_definition:
        fail("Quest reward or bilingual metadata missing.")
    if "inventory.AddCurrency(definition.CurrencyReward)" not in quest_log:
        fail("Quest completion does not grant currency.")
    if "ProgressChanged += SaveAfterQuestProgress" not in save_controller or "ProgressChanged -= SaveAfterQuestProgress" not in save_controller:
        fail("Quest acceptance/progress/completion is not checkpointed.")
    if "Defeat two creatures of the Rift" not in quest_data or "objectives, 90, 80" not in quest_data:
        fail("First quest bilingual objectives or currency reward missing.")
    if "questLog.Configure(storyQuests, progression, inventory)" not in scene:
        fail("Quest rewards are not connected to player inventory.")

    dialogue = (ROOT / "Assets/EchoesOfTheRift/Runtime/NPCs/DialogueSession.cs").read_text(encoding="utf-8")
    if "Time.timeScale = 0f" not in dialogue or "SetInputBlocked(true)" not in dialogue:
        fail("NPC dialogue must pause the world and block mobile controls.")
    if "ExitDialogueMode" not in dialogue or "Time.timeScale = previousTimeScale" not in dialogue:
        fail("NPC dialogue must restore the previous world state on close.")
    npc_definition = (ROOT / "Assets/EchoesOfTheRift/Runtime/NPCs/NPCDefinition.cs").read_text(encoding="utf-8")
    if ("completedQuestDialogueLines" not in npc_definition or
            "BuildQuestCompletionDialogue(id)" not in quest_data or
            "activeQuestLog.IsCompleted(npc.QuestIdToOffer)" not in dialogue or
            "ActiveDialogueLines" not in dialogue):
        fail("Completed quest givers must select authored post-completion dialogue.")
    ambient_villagers = (ROOT / "Assets/EchoesOfTheRift/Runtime/NPCs/AmbientVillagerWanderBehaviour.cs").read_text(encoding="utf-8")
    for resident_id in ("npc.verdant.alen", "npc.ember.baran", "npc.frost.helia", "npc.mire.sada", "npc.citadel.orin"):
        if resident_id not in quest_data:
            fail("A bilingual village resident definition is missing: " + resident_id)
    if ("Configure(new[]" not in region_builder or "CreateVillageResident(location, center, storyNpcs)" not in region_builder or
            "Update()" not in ambient_villagers or "waypointIndex = (waypointIndex + 1) % waypoints.Length" not in ambient_villagers):
        fail("Village residents are not wired to cyclic ambient wander routes.")

    locked_door = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/AncientLockedDoorInteractable.cs").read_text(encoding="utf-8")
    lever = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/AncientLeverInteractable.cs").read_text(encoding="utf-8")
    campfire = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/CampfireRestInteractable.cs").read_text(encoding="utf-8")
    chest = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/TreasureCache.cs").read_text(encoding="utf-8")
    scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
    if "item.ancient_key" not in locked_door or "Count(keyItemId)" not in locked_door:
        fail("Ancient locked door does not require its key item.")
    if "RaiseBridge" not in lever or "Vector3.Lerp" not in lever:
        fail("Ancient lever does not raise its moving bridge.")
    if "health.Restore" not in campfire or "energy.Restore" not in campfire or "stamina.Restore" not in campfire:
        fail("Campfire does not restore health, energy and stamina.")
    if "bonusRewardItem" not in chest or "items[8]" not in scene:
        fail("Treasure cache does not provide the ancient key.")
    if "CreateLockedDoor" not in scene or "CreateAncientLever" not in scene or "CreateCampfire" not in scene:
        fail("Validation scene lacks the connected world interactables.")

    treasure_cache = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/TreasureCache.cs").read_text(encoding="utf-8")
    if "bool primaryGranted" not in treasure_cache or "bool bonusGranted" not in treasure_cache:
        fail("Treasure chest reward delivery must be transactional.")
    if "opened = true;" not in treasure_cache or treasure_cache.index("opened = true;") < treasure_cache.index("bool bonusGranted"):
        fail("Treasure chest opens before all reward items are delivered.")
    if "MarkCacheOpened(persistentId)" not in treasure_cache or "IsCacheOpened(persistentId)" not in treasure_cache:
        fail("Treasure cache open state is not persistent.")
    if "MarkDoorOpened(persistentId)" not in locked_door or "IsDoorOpened(persistentId)" not in locked_door:
        fail("Ancient door open state is not persistent.")
    if "MarkMechanismActivated(persistentId)" not in lever or "IsMechanismActivated(persistentId)" not in lever:
        fail("Ancient bridge state is not persistent.")
    destructible_persistence = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/DestructibleWorldObject.cs").read_text(encoding="utf-8")
    if "MarkObjectDestroyed(persistentId)" not in destructible_persistence or "IsObjectDestroyed(persistentId)" not in destructible_persistence:
        fail("Destroyed world state is not persistent.")
    resource_drop = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/ResourceNodeInteractable.cs").read_text(encoding="utf-8")
    if "MarkWorldDropCollected(persistentId)" not in resource_drop or "IsWorldDropCollected(persistentId)" not in resource_drop:
        fail("Persistent world drops must be saved when collected.")
    if "promptEnglish" not in treasure_cache or "Inventory full" not in treasure_cache:
        fail("Treasure chest prompts must support Arabic and English.")

    hazard = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/EnvironmentalHazard.cs").read_text(encoding="utf-8")
    destructible = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/DestructibleWorldObject.cs").read_text(encoding="utf-8")
    scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
    if "OnTriggerStay" not in hazard or "new DamageInfo" not in hazard:
        fail("Environmental hazard is missing periodic trigger damage.")
    if "HandleDestroyed" not in destructible or "ResourceNodeInteractable" not in destructible:
        fail("Destructible world object does not generate a collectible drop.")
    if "CreateRiftHazard" not in scene or "CreateDestructibleRock" not in scene:
        fail("Validation scene lacks a hazard and destructible loot prop.")

    quest_catalogue = (ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs").read_text(encoding="utf-8")
    resource_node = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/ResourceNodeInteractable.cs").read_text(encoding="utf-8")
    discovery_trigger = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldMapDiscoveryTrigger.cs").read_text(encoding="utf-8")
    scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
    for quest_id in ("quest.rift_hunt", "quest.shards_for_scholar", "quest.old_bridge"):
        if quest_id not in quest_catalogue:
            fail("Missing side-quest definition: " + quest_id)
    if "world.resource_gathered." not in resource_node or '" + itemId' not in resource_node:
        fail("Resource gathering must publish an item-specific objective signal.")
    if "world.location_discovered." not in discovery_trigger or '" + location.LocationId' not in discovery_trigger:
        fail("Exploration must publish a location-specific objective signal.")
    if "EnsureStoryNPC(\"NPC_Rami.asset\"" not in quest_catalogue or        "EnsureStoryNPC(\"NPC_Sahar.asset\"" not in quest_catalogue or        "EnsureStoryNPC(\"NPC_Nabil.asset\"" not in quest_catalogue:
        fail("Hunting, collection and exploration quest givers are missing.")
    if "storyNpcs[3]" not in scene or "CreateMapDiscoveryMarker" not in scene:
        fail("Validation scene does not include all side-quest NPCs and exploration marker.")

    journal = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/QuestJournalOverlay.cs").read_text(encoding="utf-8")
    quest_log = (ROOT / "Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs").read_text(encoding="utf-8")
    scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
    if "GetJournalLines" not in quest_log or "questLog.GetJournalLines()" not in journal:
        fail("Quest journal does not display active/completed quest details.")
    if "OpenJournal" not in journal or "CloseJournal" not in journal or "Time.timeScale = 0f" not in journal:
        fail("Quest journal must have open/close and pause controls.")
    if "SetInputBlocked(true)" not in journal or "Time.timeScale = previousTimeScale" not in journal:
        fail("Quest journal does not block touch and restore world state.")
    if "QuestJournalOverlay" not in scene or "questJournal.Configure" not in scene:
        fail("Validation scene does not wire the quest journal.")

    transformation_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs").read_text(encoding="utf-8")
    transformation_capture = transformation_controller.split("public void Capture(GameSaveData data)", 1)[1].split(
        "public void Restore(GameSaveData data)", 1)[0]
    transformation_restore = transformation_controller.split("public void Restore(GameSaveData data)", 1)[1].split(
        "public bool UnlockForm(TransformationForm form)", 1)[0]
    transformation_activate = transformation_controller.split("public bool Activate(TransformationForm form)", 1)[1].split(
        "private IEnumerator ExpireAfterDuration", 1)[0]
    transformation_definition = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationDefinition.cs").read_text(encoding="utf-8")
    transformation_editmode = (ROOT / "Assets/EchoesOfTheRift/Tests/EditMode/TransformationUnlockSaveTests.cs").read_text(encoding="utf-8")
    for required in ("ClampFinite(duration, 25f, 1f, 600f)",
                     "ClampFinite(cost, 35f, 0f, 1000f)",
                     "ClampFinite(damage, 1f, 1f, 10f)",
                     "ClampFinite(movement, 1f, 1f, 5f)",
                     "ClampFinite(defense, 1f, 0f, 1f)",
                     "SanitizeAuraColor(aura)", "private void OnValidate()",
                     "float.IsNaN(value) || float.IsInfinity(value)"):
        if required not in transformation_definition:
            fail("Transformation ScriptableObject contains no finite-safe bound for: " + required)
    if "TransformationDefinition_ClampsNonFiniteStatsAndAuraChannels" not in transformation_editmode:
        fail("Transformation numeric-safety EditMode test is missing.")
    if ("TryGetFormIndex(definition.Form, out int formIndex)" not in transformation_capture or
            "unlockedForms[formIndex]" not in transformation_capture or
            "unlockedForms[index]" in transformation_capture or
            "TryGetFormIndex(definition.Form, out int formIndex)" not in transformation_restore or
            "unlockedForms[formIndex] = true" not in transformation_restore or
            "TryGetFormIndex(form, out int formIndex)" not in transformation_activate or
            "!unlockedForms[formIndex]" not in transformation_activate or
            "private static bool TryGetFormIndex" not in transformation_controller or
            "unlockedForms[0] = true" not in transformation_controller):
        fail("Transformation unlock/save state must use validated TransformationForm identity, not catalogue array order.")
    for required in ("RestoreAndCapture_UseFormIdentityNotCatalogueArrayOrder",
                     "RestoreCaptureAndUnlock_InvalidEnumValuesAreIgnoredSafely",
                     "Restore_AlwaysKeepsTheIntroductoryFormUnlocked"):
        if required not in transformation_editmode:
            fail("Unity EditMode transformation save regression is missing: " + required)

    boss_progression = (ROOT / "Assets/EchoesOfTheRift/Runtime/Bosses/BossProgression.cs").read_text(encoding="utf-8")
    bootstrap = (ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs").read_text(encoding="utf-8")
    if ("subscribedBossProgression.BossDefeated += HandleBossDefeated" not in transformation_controller or
            "definition.UnlockBossId != bossId" not in transformation_controller or
            "bossProgression.IsBossDefeated(definition.UnlockBossId)" not in transformation_controller or
            "ResolveBossUnlocks();" not in transformation_restore or
            "public bool IsFormUnlocked(TransformationForm form)" not in transformation_controller):
        fail("Transformation milestone unlocks are not connected to boss events and restored boss progression.")
    if ("BossDefeated?.Invoke(bossId)" not in boss_progression or
            "saveController.SaveNow(out string error)" not in boss_progression or
            boss_progression.find("BossDefeated?.Invoke(bossId)") >
            boss_progression.find("saveController.SaveNow(out string error)")):
        fail("Boss completion must publish its transformation unlock before saving the milestone.")
    for required in ('unlockBossId: "boss.verdant_guardian"',
                     'unlockBossId: "boss.frost_warden"',
                     'unlockBossId: "boss.mire_oracle"'):
        if required not in bootstrap:
            fail("A regional transformation unlock milestone is missing from game data: " + required)
    if ("public event System.Action<TransformationDefinition> FormUnlocked" not in transformation_controller or
            "bool wasUnlocked = unlockedForms[formIndex]" not in transformation_controller or
            "if (!wasUnlocked)" not in transformation_controller or
            "FormUnlocked?.Invoke(forms[index])" not in transformation_controller):
        fail("Transformation unlock notifications must be emitted only once for a newly unlocked form.")
    for required in ("subscribedTransformations.FormUnlocked += HandleTransformationUnlocked",
                     "subscribedTransformations.FormUnlocked -= HandleTransformationUnlocked",
                     "BuildMilestoneToast()",
                     '"Transformation Unlock Milestone Toast"',
                     "NEW TRANSFORMATION UNLOCKED:",
                     "definition.DisplayName",
                     "milestoneToastUntil = Time.unscaledTime + 5.5f",
                     "Time.unscaledTime >= milestoneToastUntil"):
        if required not in premium_hud:
            fail("Gameplay HUD transformation milestone toast is incomplete: " + required)
    if "UnlockForm_EmitsOneMilestoneNotificationAndRestoreEmitsNone" not in transformation_editmode:
        fail("Unity EditMode test for one-time transformation milestone notifications is missing.")
    visual_set = (ROOT / "Assets/EchoesOfTheRift/Runtime/Transformations/TransformationVisualSet.cs").read_text(encoding="utf-8")
    generated_importer = (ROOT / "Assets/EchoesOfTheRift/Editor/GeneratedArtAssetPostprocessor.cs").read_text(encoding="utf-8")
    generated_scene_builder = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
    combat_controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
    visual_playmode = (ROOT / "Assets/EchoesOfTheRift/Tests/PlayMode/TransformationVisualSetPlayModeTests.cs").read_text(encoding="utf-8")
    art_tests = (ROOT / "tests/test_generated_art_pipeline.py").read_text(encoding="utf-8")
    if ("public Renderer[] ActivateForm(TransformationForm form)" not in visual_set or
            "public Renderer[] RestoreBaseVisual()" not in visual_set or
            "activeAnimator = activeEntry.VisualRoot.GetComponentInChildren<Animator>(true)" not in visual_set or
            'activeAnimator.SetFloat("MoveSpeed"' not in visual_set or
            "visualSet.ActivateForm(definition.Form)" not in transformation_controller or
            "visualSet.RestoreBaseVisual()" not in transformation_controller or
            'activationTrigger = "Transform"' not in transformation_controller or
            "CreateGeneratedTransformationVisualSet(player, warrior, motor)" not in generated_scene_builder or
            "ModelImporterAnimationType.Generic" not in generated_importer or
            "ModelImporterAvatarSetup.CreateFromThisModel" not in generated_importer or
            "BlendTreeType.Simple1D" not in generated_importer or
            '"Transform_End", "TransformEnd"' not in generated_importer or
            "root.AddComponent<LODGroup>()" not in generated_importer or
            "visualSet.ActiveAnimator" not in combat_controller):
        fail("Blender-imported rigged transformation visuals are not fully connected to the Unity player/Animator/LOD path.")
    for required in ("ActivateForm_ShowsOnlyTheSelectedRigAndReturnsItsRenderers",
                     "SwitchingForms_HidesThePreviousRigWithoutDuplicatingVisibleCharacters",
                     "RestoreBaseVisual_HidesEveryFormAndRestoresTheOriginalHero",
                     "ActivateMissingForm_DoesNotHideTheCurrentCharacter"):
        if required not in visual_playmode:
            fail("Unity PlayMode transformation visual regression is missing: " + required)
    for required in ("test_committed_blender_assets_have_verified_hashes_and_distinct_form_geometry",
                     "test_unity_importer_builds_rigged_prefabs_animators_and_environment_lod_group",
                     "test_generated_character_prefabs_are_wired_to_live_transformation_switching"):
        if required not in art_tests:
            fail("Generated art pipeline source regression is missing: " + required)
    for required in ("BossVictory_UnlocksOnlyTheTransformationConfiguredForThatMilestone",
                     "Restore_ReconcilesBossMilestonesWithTransformationUnlocks"):
        if required not in transformation_editmode:
            fail("Unity EditMode boss transformation unlock regression is missing: " + required)

    gd_sources = list(ROOT.rglob("*.gd"))
    godot_sources = [
        path for path in gd_sources
        if path.relative_to(ROOT).parts and path.relative_to(ROOT).parts[0] == "godot"
    ]
    unexpected_gd_sources = [path for path in gd_sources if path not in godot_sources]
    if unexpected_gd_sources:
        fail(
            "GDScript source is allowed only inside the explicit godot/ migration subtree: "
            + ", ".join(str(path.relative_to(ROOT)) for path in unexpected_gd_sources)
        )
    print(f"PASS: {len(godot_sources)} Godot GDScript source files are isolated under godot/.")

    print("Repository validation passed.")
    print("Unity import, C# compilation, Unity tests, Android build, and device profiling remain unverified.")


if __name__ == "__main__":
    main()
