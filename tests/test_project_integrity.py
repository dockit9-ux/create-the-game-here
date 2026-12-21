import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class ProjectIntegrityTests(unittest.TestCase):
    def test_manifest_is_valid_and_pinned(self):
        manifest = json.loads((ROOT / "Packages/manifest.json").read_text(encoding="utf-8"))
        self.assertEqual(manifest["dependencies"]["com.unity.render-pipelines.universal"], "17.3.0")
        self.assertEqual(manifest["dependencies"]["com.unity.inputsystem"], "1.20.2")
        self.assertEqual(manifest["dependencies"]["com.unity.ugui"], "2.0.0")
        runtime_assembly = json.loads((ROOT / "Assets/EchoesOfTheRift/Runtime/EchoesOfTheRift.Runtime.asmdef").read_text(encoding="utf-8"))
        self.assertIn("UnityEngine.UI", runtime_assembly["references"])
        self.assertIn("Unity.TextMeshPro", runtime_assembly["references"])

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

    def test_input_actions_include_combat_abilities_and_interaction(self):
        actions = json.loads(
            (ROOT / "Assets/EchoesOfTheRift/Input/PlayerControls.inputactions").read_text(
                encoding="utf-8"
            )
        )
        gameplay = next(item for item in actions["maps"] if item["name"] == "Gameplay")
        names = {item["name"] for item in gameplay["actions"]}
        required = {
            "Move", "Look", "Jump", "Sprint", "LightAttack", "HeavyAttack",
            "Dodge", "Block", "Transform", "Ability", "SecondaryAbility", "CycleAbility", "Interact"
        }
        self.assertTrue(required.issubset(names))

    def test_blockout_and_gameplay_systems_exist(self):
        paths = (
            "Assets/EchoesOfTheRift/Runtime/Art/ProceduralStickWarrior.cs",
            "Assets/EchoesOfTheRift/Runtime/Art/ProceduralRiftCreature.cs",
            "Assets/EchoesOfTheRift/Runtime/Progression/PlayerProgression.cs",
            "Assets/EchoesOfTheRift/Runtime/Progression/SkillDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/Quests/QuestDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/Quests/QuestSignalBus.cs",
            "Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs",
            "Assets/EchoesOfTheRift/Runtime/World/PlayerInteractor.cs",
            "Assets/EchoesOfTheRift/Runtime/World/TreasureCache.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldRegionDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldRegionLoader.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldRegionGate.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldDiscoveryState.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldAtmosphereController.cs",
            "Assets/EchoesOfTheRift/Runtime/World/RegionSpawnPoint.cs",
            "Assets/EchoesOfTheRift/Runtime/World/RegionDiscoveryTrigger.cs",
            "Assets/EchoesOfTheRift/Runtime/World/WorldMapLocationDefinition.cs",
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
            "Assets/EchoesOfTheRift/Runtime/World/ResourceNodeInteractable.cs",
            "Assets/EchoesOfTheRift/Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/MobileTouchControlsOverlay.cs",
            "Assets/EchoesOfTheRift/Editor/MobileUrpProjectSetup.cs",
            "Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/MainMenuBackdropController.cs",
            "Assets/EchoesOfTheRift/Runtime/UI/OpeningCinematicController.cs",
            "Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs",
            "Assets/EchoesOfTheRift/Runtime/Abilities/RiftAbilityProjectile.cs",
            "Assets/EchoesOfTheRift/Runtime/Localization/GameLocale.cs",
            "Assets/EchoesOfTheRift/Runtime/NPCs/NPCDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/NPCs/DialogueSession.cs",
            "Assets/EchoesOfTheRift/Runtime/NPCs/NPCInteractable.cs",
            "Assets/EchoesOfTheRift/Runtime/Bosses/BossDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs",
            "Assets/EchoesOfTheRift/Runtime/Bosses/BossRiftProjectile.cs",
            "Assets/EchoesOfTheRift/Runtime/Bosses/BossProgression.cs",
            "Assets/EchoesOfTheRift/Runtime/Inventory/InventoryItemDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerInventory.cs",
            "Assets/EchoesOfTheRift/Runtime/Inventory/ArmourDefinition.cs",
            "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerEquipment.cs",
        )
        for path in paths:
            self.assertTrue((ROOT / path).is_file(), path)

    def test_damage_source_contract_is_consistent(self):
        damage = (ROOT / "Assets/EchoesOfTheRift/Runtime/Combat/DamageInfo.cs").read_text(encoding="utf-8")
        health = (ROOT / "Assets/EchoesOfTheRift/Runtime/Combat/CombatHealth.cs").read_text(encoding="utf-8")
        self.assertIn("GameObject Source", damage)
        self.assertIn("LastDamageInstigator = damage.Source", health)
        self.assertNotIn("damage.Instigator", health)

    def test_region_loader_preserves_saved_transform_on_initial_load(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldRegionLoader.cs").read_text(encoding="utf-8")
        self.assertIn("preserveSavedPosition", source)
        self.assertIn("savedPosition, savedRotation", source)
        self.assertIn("saveController.SaveNow", source)

    def test_boss_rewards_are_idempotent_and_shockwaves_deduplicate_targets(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs").read_text(encoding="utf-8")
        self.assertIn("playerBossLedger.IsBossDefeated", source)
        self.assertIn("shockwaveTargets.Add(targetHealth)", source)
        self.assertIn("BossReady", source)

    def test_equipment_unlock_upgrade_and_defence_contracts(self):
        equipment = (ROOT / "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerEquipment.cs").read_text(encoding="utf-8")
        combat = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
        health = (ROOT / "Assets/EchoesOfTheRift/Runtime/Combat/CombatHealth.cs").read_text(encoding="utf-8")
        self.assertIn("TryUnlockWeapon", equipment)
        self.assertIn("TryUpgradeEquippedWeapon", equipment)
        self.assertIn("TryEquipArmour", equipment)
        self.assertIn("weaponUpgradeMultiplier", combat)
        self.assertIn("equipmentDamageMultiplier", health)

    def test_shrine_resolves_live_player_discovery_state(self):
        shrine = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldShrineInteractable.cs").read_text(encoding="utf-8")
        self.assertIn("ResolveDiscoveryState(interactor)", shrine)
        self.assertIn("GetComponentInParent<WorldDiscoveryState>()", shrine)
        self.assertIn("map?.OpenMapForRegion", shrine)

    def test_map_locations_are_persisted_and_fast_travel_requires_shrine_discovery(self):
        discovery = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldDiscoveryState.cs").read_text(encoding="utf-8")
        controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldMapController.cs").read_text(encoding="utf-8")
        loader = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldRegionLoader.cs").read_text(encoding="utf-8")
        self.assertIn("data.discoveredLocationIds", discovery)
        self.assertIn("IsLocationDiscovered(locationId)", controller)
        self.assertIn("location.IsFastTravelPoint", controller)
        self.assertIn("LoadRegionAt", controller)
        self.assertIn("overridePosition.Value", loader)

    def test_mobile_touch_overlay_mirrors_and_hides_for_menus(self):
        overlay = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MobileTouchControlsOverlay.cs").read_text(encoding="utf-8")
        mobile = (ROOT / "Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs").read_text(encoding="utf-8")
        self.assertIn("LogicalToScreenPoint", overlay)
        self.assertIn("IsLeftHandedLayout", overlay)
        self.assertIn("settings.IsPaused", overlay)
        self.assertIn("worldMap.IsOpen", overlay)
        self.assertIn("MovementOriginPixels", mobile)
        self.assertIn("ConsumeLockOnPressed", mobile)

    def test_runtime_performance_overlay_reports_frame_memory_ai_and_streaming(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs").read_text(encoding="utf-8")
        self.assertIn("Time.unscaledDeltaTime", source)
        self.assertIn("Profiler.GetTotalAllocatedMemoryLong", source)
        self.assertIn("Profiler.GetTotalReservedMemoryLong", source)
        self.assertIn("FindObjectsByType<EnemyBrain>", source)
        self.assertIn("FindObjectsByType<BossBrain>", source)
        self.assertIn("regionLoader.IsLoading", source)

    def test_opening_cinematic_is_generated_and_skippable_by_touch(self):
        intro = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/OpeningCinematicController.cs").read_text(encoding="utf-8")
        menu = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs").read_text(encoding="utf-8")
        builder = (ROOT / "Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs").read_text(encoding="utf-8")
        self.assertIn("Touchscreen.current", intro)
        self.assertIn("Skip Intro", intro)
        self.assertIn("CompleteAndLoad", intro)
        self.assertIn("OpeningScenePath", builder)
        self.assertIn("LoadSceneWithTransition(openingSceneName)", menu)

    def test_main_menu_has_a_generated_3d_scene_and_animated_transitions(self):
        backdrop = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MainMenuBackdropController.cs").read_text(encoding="utf-8")
        menu = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs").read_text(encoding="utf-8")
        builder = (ROOT / "Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs").read_text(encoding="utf-8")
        self.assertIn("Rotating Rift Portal", backdrop)
        self.assertIn("portalRoot.Rotate", backdrop)
        self.assertIn("ProceduralStickWarrior", builder)
        self.assertIn("entranceDuration", menu)
        self.assertIn("LoadSceneAfterTransition", menu)

    def test_main_menu_scene_builder_and_game_entry_flows_are_connected(self):
        builder = (ROOT / "Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs").read_text(encoding="utf-8")
        menu = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs").read_text(encoding="utf-8")
        build = (ROOT / "Assets/EchoesOfTheRift/Editor/UnityAndroidBuild.cs").read_text(encoding="utf-8")
        self.assertIn("MainMenu.unity", builder)
        self.assertIn("SetBuildSceneOrder", builder)
        self.assertIn("ContinueGame", menu)
        self.assertIn("StartNewGame", menu)
        self.assertIn("GameLocale.SetLanguage", menu)
        self.assertIn("MainMenuSceneBuilder.EnsureGenerated()", build)

    def test_android_build_requires_an_active_urp_pipeline(self):
        setup = (ROOT / "Assets/EchoesOfTheRift/Editor/MobileUrpProjectSetup.cs").read_text(encoding="utf-8")
        build = (ROOT / "Assets/EchoesOfTheRift/Editor/UnityAndroidBuild.cs").read_text(encoding="utf-8")
        self.assertIn("GraphicsSettings.defaultRenderPipeline = asset", setup)
        self.assertIn("ValidateActivePipeline", setup)
        self.assertIn("MobileUrpProjectSetup.ValidateActivePipeline()", build)

    def test_target_lock_and_perfect_parry_are_integrated(self):
        lock_on = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/LockOnTargeting.cs").read_text(encoding="utf-8")
        camera = (ROOT / "Assets/EchoesOfTheRift/Runtime/Camera/OrbitCameraRig.cs").read_text(encoding="utf-8")
        health = (ROOT / "Assets/EchoesOfTheRift/Runtime/Combat/CombatHealth.cs").read_text(encoding="utf-8")
        combat = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
        self.assertIn("Gameplay/LockOn", lock_on)
        self.assertIn("SetLockTarget", camera)
        self.assertIn("PerfectParried", health)
        self.assertIn("ApplyStagger", combat)
        self.assertIn("SetLockedTarget", combat)

    def test_blacksmith_herbalist_and_trader_use_saved_currency_transactions(self):
        shop = (ROOT / "Assets/EchoesOfTheRift/Runtime/Shops/PlayerEquipmentShopController.cs").read_text(encoding="utf-8")
        shopkeeper = (ROOT / "Assets/EchoesOfTheRift/Runtime/Shops/ShopkeeperInteractable.cs").read_text(encoding="utf-8")
        equipment = (ROOT / "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerEquipment.cs").read_text(encoding="utf-8")
        scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
        self.assertIn("TryUnlockWeapon", shop)
        self.assertIn("TryUnlockArmour", shop)
        self.assertIn("TryUpgradeEquippedWeapon", shop)
        self.assertIn("TryUpgradeEquippedArmour", shop)
        self.assertIn("TrySpendCurrency", shop)
        self.assertIn("SaveNow", shop)
        self.assertIn("ShopkeeperInteractable", shopkeeper)
        self.assertIn("GetWeaponUpgradeLevelFor", equipment)
        self.assertIn("ShopRole.Blacksmith", scene)
        self.assertIn("ShopRole.Herbalist", scene)
        self.assertIn("ShopRole.Trader", scene)

    def test_inventory_panel_lists_items_and_uses_consumables(self):
        overlay = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/PlayerInventoryOverlay.cs").read_text(encoding="utf-8")
        inventory = (ROOT / "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerInventory.cs").read_text(encoding="utf-8")
        self.assertIn("inventory.Items", overlay)
        self.assertIn("inventory.Currency", overlay)
        self.assertIn("TryUseItem", overlay)
        self.assertIn("SaveNow", overlay)
        self.assertIn("GetItemDefinition", inventory)

    def test_treasure_cache_commits_only_after_all_rewards_are_added(self):
        chest = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/TreasureCache.cs").read_text(encoding="utf-8")
        self.assertIn("bool primaryGranted", chest)
        self.assertIn("bool bonusGranted", chest)
        self.assertIn("opened = true;", chest)
        self.assertLess(chest.index("bool bonusGranted"), chest.index("opened = true;"))
        self.assertIn("GameLocale.Text(promptArabic, promptEnglish)", chest)

    def test_quest_journal_lists_active_and_completed_quests_and_pauses_gameplay(self):
        journal = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/QuestJournalOverlay.cs").read_text(encoding="utf-8")
        log = (ROOT / "Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs").read_text(encoding="utf-8")
        scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
        self.assertIn("GetJournalLines", log)
        self.assertIn("questLog.GetJournalLines()", journal)
        self.assertIn("CompletedQuestIds", log)
        self.assertIn("OpenJournal", journal)
        self.assertIn("CloseJournal", journal)
        self.assertIn("SetInputBlocked(true)", journal)
        self.assertIn("questJournal.Configure", scene)

    def test_side_quests_have_distinct_resource_and_location_objectives(self):
        bootstrap = (ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs").read_text(encoding="utf-8")
        resource = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/ResourceNodeInteractable.cs").read_text(encoding="utf-8")
        discovery = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldMapDiscoveryTrigger.cs").read_text(encoding="utf-8")
        scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
        for quest_id in ("quest.rift_hunt", "quest.shards_for_scholar", "quest.old_bridge"):
            self.assertIn(quest_id, bootstrap)
        self.assertIn("world.resource_gathered." + '" + itemId', resource)
        self.assertIn("world.location_discovered." + '" + location.LocationId', discovery)
        self.assertIn("NPC_Rami.asset", bootstrap)
        self.assertIn("NPC_Sahar.asset", bootstrap)
        self.assertIn("NPC_Nabil.asset", bootstrap)
        self.assertIn("storyNpcs[3]", scene)
        self.assertIn("CreateMapDiscoveryMarker", scene)

    def test_environmental_hazards_and_destructible_props_are_functional(self):
        hazard = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/EnvironmentalHazard.cs").read_text(encoding="utf-8")
        destructible = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/DestructibleWorldObject.cs").read_text(encoding="utf-8")
        scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
        self.assertIn("OnTriggerStay", hazard)
        self.assertIn("new DamageInfo", hazard)
        self.assertIn("HandleDestroyed", destructible)
        self.assertIn("ResourceNodeInteractable", destructible)
        self.assertIn("CreateRiftHazard", scene)
        self.assertIn("CreateDestructibleRock", scene)

    def test_keys_locked_doors_levers_bridges_and_campfires_are_interactable(self):
        door = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/AncientLockedDoorInteractable.cs").read_text(encoding="utf-8")
        lever = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/AncientLeverInteractable.cs").read_text(encoding="utf-8")
        campfire = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/CampfireRestInteractable.cs").read_text(encoding="utf-8")
        chest = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/TreasureCache.cs").read_text(encoding="utf-8")
        scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
        self.assertIn("item.ancient_key", door)
        self.assertIn("Count(keyItemId)", door)
        self.assertIn("RaiseBridge", lever)
        self.assertIn("Vector3.Lerp", lever)
        self.assertIn("health.Restore", campfire)
        self.assertIn("energy.Restore", campfire)
        self.assertIn("bonusRewardItem", chest)
        self.assertIn("CreateLockedDoor", scene)
        self.assertIn("CreateAncientLever", scene)
        self.assertIn("CreateCampfire", scene)

    def test_dialogue_pauses_and_restores_gameplay_controls(self):
        dialogue = (ROOT / "Assets/EchoesOfTheRift/Runtime/NPCs/DialogueSession.cs").read_text(encoding="utf-8")
        hud = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/BasicGameplayHUD.cs").read_text(encoding="utf-8")
        self.assertIn("Time.timeScale = 0f", dialogue)
        self.assertIn("SetInputBlocked(true)", dialogue)
        self.assertIn("motor.enabled = false", dialogue)
        self.assertIn("interactor.enabled = false", dialogue)
        self.assertIn("Time.timeScale = previousTimeScale", dialogue)
        self.assertIn("ExitDialogueMode", dialogue)
        self.assertIn("!dialogueSession.IsActive", hud)

    def test_quest_completion_awards_experience_currency_and_checkpoints_progress(self):
        quest = (ROOT / "Assets/EchoesOfTheRift/Runtime/Quests/QuestDefinition.cs").read_text(encoding="utf-8")
        log = (ROOT / "Assets/EchoesOfTheRift/Runtime/Quests/QuestLog.cs").read_text(encoding="utf-8")
        save = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/PlayerSaveController.cs").read_text(encoding="utf-8")
        bootstrap = (ROOT / "Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs").read_text(encoding="utf-8")
        self.assertIn("CurrencyReward", quest)
        self.assertIn("DisplayTitle", quest)
        self.assertIn("inventory.AddCurrency(definition.CurrencyReward)", log)
        self.assertIn("ProgressChanged?.Invoke()", log)
        self.assertIn("SaveAfterQuestProgress", save)
        self.assertIn("objectives, 90, 80", bootstrap)
        self.assertIn("Defeat two creatures of the Rift", bootstrap)

    def test_crafting_consumes_materials_and_commits_the_result(self):
        inventory = (ROOT / "Assets/EchoesOfTheRift/Runtime/Inventory/PlayerInventory.cs").read_text(encoding="utf-8")
        crafting = (ROOT / "Assets/EchoesOfTheRift/Runtime/Crafting/PlayerCraftingController.cs").read_text(encoding="utf-8")
        scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
        self.assertIn("CanAddItem", inventory)
        self.assertIn("if (!CanAddItem(itemId, amount)) return false;", inventory)
        self.assertIn("TryRemoveItem", crafting)
        self.assertIn("TryAddItem", crafting)
        self.assertIn("RestoreIngredients", crafting)
        self.assertIn("SaveNow", crafting)
        self.assertIn("CreateCraftingStation", scene)
        self.assertIn("CreateResourceNode", scene)

    def test_save_slots_are_independent_and_legacy_save_is_preserved_in_slot_one(self):
        service = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/SaveService.cs").read_text(encoding="utf-8")
        menu = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs").read_text(encoding="utf-8")
        self.assertIn("SaveSlotCount = 3", service)
        self.assertIn("echoes-save-slot-", service)
        self.assertIn("TryLoadSlot", service)
        self.assertIn("slot == 1", service)
        self.assertIn("LegacySavePath", service)
        self.assertIn("HasValidSaveInSlot(selectedSaveSlot)", menu)
        self.assertIn("DeleteSaveInSlot(selectedSaveSlot", menu)
        self.assertIn("DrawOverwriteConfirmation", menu)

    def test_main_menu_settings_save_as_preferences_without_dummy_game_save(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs").read_text(encoding="utf-8")
        self.assertIn("RestoreFromPlayerPrefs", source)
        self.assertIn("eotr.settings.quality", source)
        self.assertIn("showPauseButton", source)
        self.assertIn("PlayerPrefs.Save()", source)
        self.assertIn("SaveService.TryLoad(out GameSaveData existingData", source)
        self.assertIn("never create a Continue entry", source)

    def test_mobile_settings_quality_audio_and_haptics_are_wired(self):
        settings = (ROOT / "Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs").read_text(encoding="utf-8")
        touch = (ROOT / "Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs").read_text(encoding="utf-8")
        camera = (ROOT / "Assets/EchoesOfTheRift/Runtime/Camera/OrbitCameraRig.cs").read_text(encoding="utf-8")
        self.assertIn("Application.targetFrameRate", settings)
        self.assertIn("QualitySettings.shadowDistance", settings)
        audio = (ROOT / "Assets/EchoesOfTheRift/Runtime/Settings/AudioChannelSource.cs").read_text(encoding="utf-8")
        self.assertIn("AudioLevelsChanged", settings)
        self.assertIn("VolumeFor(channel)", audio)
        self.assertIn("SetControlPreferences", settings)
        self.assertIn("Handheld.Vibrate()", touch)
        overlay = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/MobileTouchControlsOverlay.cs").read_text(encoding="utf-8")
        self.assertIn('radius, touchInput.IsBlockHeld', overlay)
        self.assertIn("leftHandedLayout", touch)
        self.assertIn("SetReducedCameraShake", camera)

    def test_save_schema_supports_migration_and_rpg_state(self):
        save = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/GameSaveData.cs").read_text(encoding="utf-8")
        service = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/SaveService.cs").read_text(encoding="utf-8")
        self.assertIn("schemaVersion = 8", save)
        self.assertIn("loaded.schemaVersion == 5", service)
        self.assertIn("loaded.schemaVersion == 6", service)
        self.assertIn("loaded.schemaVersion == 3", service)
        self.assertIn("loaded.schemaVersion == 2", service)
        self.assertIn("loaded.schemaVersion == 1", service)
        self.assertIn("activeQuestProgress", save)
        self.assertIn("unlockedSkillIds", save)
        self.assertIn("completedBossIds", save)
        self.assertIn("inventoryStacks", save)
        self.assertIn("unlockedWeaponIds", save)
        self.assertIn("weaponUpgrades", save)
        self.assertIn("equippedArmourId", save)
        self.assertIn("discoveredLocationIds", save)
        self.assertIn("musicVolume", save)
        self.assertIn("targetFrameRate", save)
        self.assertIn("leftHandedLayout", save)
        self.assertIn("renderScale", save)
        self.assertIn("textureMipmapLimit", save)
        self.assertIn("shadowDistance", save)
        self.assertIn("lodDetailScale", save)
        self.assertIn("softParticles", save)


    def test_runtime_assembly_declares_the_urp_runtime_reference(self):
        import json
        asmdef = json.loads((ROOT / "Assets/EchoesOfTheRift/Runtime/EchoesOfTheRift.Runtime.asmdef").read_text(encoding="utf-8"))
        self.assertIn("Unity.RenderPipelines.Universal.Runtime", asmdef["references"])

    def test_stamina_resource_supports_costs_delayed_regeneration_and_clamping(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Combat/StaminaResource.cs").read_text(encoding="utf-8")
        self.assertIn("TrySpend(float amount)", source)
        self.assertIn("regenerationDelaySeconds", source)
        self.assertIn("regenerationPerSecond * Time.deltaTime", source)
        self.assertIn("Mathf.Clamp", source)
        self.assertIn("ValueChanged", source)

    def test_stamina_is_spent_by_sprint_jump_dodge_heavy_attack_and_guard(self):
        motor = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/ThirdPersonPlayerMotor.cs").read_text(encoding="utf-8")
        combat = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
        self.assertIn("sprintStaminaPerSecond * Time.deltaTime", motor)
        self.assertIn("jumpStaminaCost", motor)
        self.assertIn("heavyAttackStaminaCost", combat)
        self.assertIn("dodgeStaminaCost", combat)
        self.assertIn("blockStaminaPerSecond * Time.deltaTime", combat)

    def test_stamina_is_saved_and_migrated_from_schema_five(self):
        data = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/GameSaveData.cs").read_text(encoding="utf-8")
        service = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/SaveService.cs").read_text(encoding="utf-8")
        controller = (ROOT / "Assets/EchoesOfTheRift/Runtime/Save/PlayerSaveController.cs").read_text(encoding="utf-8")
        self.assertIn("public float stamina = 100f", data)
        self.assertIn("loaded.schemaVersion == 5", service)
        self.assertIn("loaded.stamina = 100f", service)
        self.assertIn("stamina.SetCurrent(data.stamina)", controller)
        self.assertIn("stamina = stamina != null ? stamina.Current : 100f", controller)

    def test_stamina_is_exposed_in_hud_and_validation_scene(self):
        hud = (ROOT / "Assets/EchoesOfTheRift/Runtime/UI/BasicGameplayHUD.cs").read_text(encoding="utf-8")
        scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
        self.assertIn("التحمل", hud)
        self.assertIn("playerStamina.Normalized", hud)
        self.assertIn("player.AddComponent<StaminaResource>()", scene)


    def test_combat_buffers_inputs_and_uses_weapon_specific_combo_lengths(self):
        combat = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
        self.assertIn("comboBufferSeconds", combat)
        self.assertIn("BufferAttack(true)", combat)
        self.assertIn("BufferAttack(false)", combat)
        self.assertIn("TryStartBufferedAttack()", combat)
        self.assertIn("WeaponCategory.DualBlades: return 4", combat)
        self.assertIn("WeaponCategory.Greatsword: return 2", combat)
        self.assertIn("WeaponCategory.Bow: return 1", combat)
        self.assertIn('SetIntegerAnimationParameter("WeaponCategory"', combat)
        self.assertIn('SetIntegerAnimationParameter("ComboStep"', combat)


    def test_campfire_restores_all_player_resources(self):
        campfire = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/CampfireRestInteractable.cs").read_text(encoding="utf-8")
        self.assertIn("needsStamina", campfire)
        self.assertIn("stamina.Restore(staminaRestore)", campfire)


    def test_mobile_pinch_zoom_is_routed_to_bounded_orbit_camera_distance(self):
        touch = (ROOT / "Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs").read_text(encoding="utf-8")
        camera = (ROOT / "Assets/EchoesOfTheRift/Runtime/Camera/OrbitCameraRig.cs").read_text(encoding="utf-8")
        self.assertIn("pinchFinger", touch)
        self.assertIn("UpdatePinchDistance", touch)
        self.assertIn("ConsumeZoomDelta", touch)
        self.assertIn("mobileInput.ConsumeZoomDelta()", camera)
        self.assertIn("minimumDistance", camera)
        self.assertIn("maximumDistance", camera)


    def test_day_night_cycle_has_night_dawn_noon_and_sunset_phases(self):
        atmosphere = (ROOT / "Assets/EchoesOfTheRift/Runtime/World/WorldAtmosphereController.cs").read_text(encoding="utf-8")
        self.assertIn("EvaluateDaylight(timeOfDay)", atmosphere)
        self.assertIn("(Mathf.Repeat(normalizedTime, 1f) - 0.25f)", atmosphere)
        self.assertIn("2f * Mathf.PI", atmosphere)
        self.assertIn("Mathf.Clamp01(Mathf.Sin(cycleAngle))", atmosphere)
        self.assertIn("timeOfDay + Time.deltaTime / fullDayDurationSeconds", atmosphere)



    def test_migration_validator_allows_gdscript_only_inside_godot_subtree(self):
        validator = (ROOT / "scripts/validate_repo.py").read_text(encoding="utf-8")
        self.assertIn('path.relative_to(ROOT).parts[0] == "godot"', validator)
        self.assertIn("unexpected_gd_sources", validator)
        self.assertIn("GDScript source is allowed only inside the explicit godot/", validator)
        self.assertIn("Unity/C#", validator) if "Unity/C#" in validator else self.assertIn("Unity source", validator)


if __name__ == "__main__":
    unittest.main()
