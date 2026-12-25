import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path):
    return (ROOT / path).read_text(encoding="utf-8")


class PremiumCanvasUiTests(unittest.TestCase):
    def test_ugui_package_and_runtime_assembly_reference_are_pinned(self):
        manifest = json.loads(read("Packages/manifest.json"))
        self.assertEqual(manifest["dependencies"]["com.unity.ugui"], "2.0.0")
        assembly = json.loads(read("Assets/EchoesOfTheRift/Runtime/EchoesOfTheRift.Runtime.asmdef"))
        self.assertIn("UnityEngine.UI", assembly["references"])
        self.assertIn("Unity.TextMeshPro", assembly["references"])
        setup = read("Assets/EchoesOfTheRift/Editor/PremiumUiProjectSetup.cs")
        self.assertIn("TMP Essential Resources.unitypackage", setup)
        self.assertIn("AssetDatabase.ImportPackage", setup)
        self.assertIn("EnsureTextMeshProResources", read("Assets/Editor/CloudBuildPreExport.cs"))

    def test_canvas_factory_uses_scaler_event_system_and_mobile_safe_area(self):
        source = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumCanvasUIFactory.cs")
        for contract in (
            "RenderMode.ScreenSpaceOverlay",
            "CanvasScaler.ScaleMode.ScaleWithScreenSize",
            "GraphicRaycaster",
            "InputSystemUIInputModule",
            "Screen.safeArea",
            "CreateButton(",
            "CreateSlider(",
        ):
            self.assertIn(contract, source)

    def test_canvas_text_is_rtl_text_mesh_pro_and_requests_arabic_font_fallback(self):
        source = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumCanvasUIFactory.cs")
        self.assertIn("RTLTextMeshPro text", source)
        self.assertIn("text.PreserveNumbers = true", source)
        self.assertIn("text.Farsi = false", source)
        self.assertIn("text.FixTags = true", source)
        self.assertIn("Font.GetOSInstalledFontNames()", source)
        self.assertIn("TMP_FontAsset.CreateFontAsset", source)

    def test_main_menu_canvas_is_connected_to_real_save_flows_and_localization(self):
        view = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumMainMenuCanvasView.cs")
        controller = read("Assets/EchoesOfTheRift/Runtime/UI/MainMenuController.cs")
        for contract in (
            "SaveService.HasValidSaveInSlot(slot)",
            "UiSelectSaveSlot",
            "UiRequestNewGame",
            "UiConfirmOverwrite",
            "UiRequestContinue",
            "ToggleLanguage",
            "IsOverwriteConfirmationOpen",
            "IsCreditsOpen",
        ):
            self.assertIn(contract, view + controller)
        self.assertIn("PremiumMainMenuCanvasView.IsActive", controller)

    def test_main_menu_and_settings_panels_are_responsive_to_android_viewport(self):
        source = read("godot/Scripts/UI/MainMenuController.cs")
        self.assertIn("ComputeResponsivePanelSize", source)
        self.assertIn("ComputeResponsiveSliderWidth", source)
        self.assertIn("_layoutViewport.SizeChanged += OnViewportSizeChanged", source)
        self.assertIn("_layoutViewport.SizeChanged -= OnViewportSizeChanged", source)
        self.assertIn("_overlayScroll.CustomMinimumSize = panelSize - new Vector2(28f, 28f)", source)
        self.assertNotIn("CustomMinimumSize = new Vector2(440, 600)", source)
        self.assertNotIn("CustomMinimumSize = new Vector2(340,24)", source)
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("main_menu_settings_panels_and_sliders_fit_landscape_phone_portrait_phone_and_tablet_viewports", runner)

    def test_gameplay_canvas_is_bound_to_live_gameplay_state(self):
        source = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumGameplayCanvasView.cs")
        for contract in (
            "health.CurrentHealth",
            "energy.Current",
            "stamina.Current",
            "transformations.CurrentForm",
            "questLog.CurrentObjectiveLine",
            "trackedBoss.HealthFraction",
            "targetLock.LockedHealth",
            "interactor.CurrentPrompt",
            "dialogue?.AcceptQuest()",
            "dialogue?.Advance()",
            "dialogue?.Close()",
            "combat.HeavyChargeProgress",
            "worldMap?.OpenMap()",
            "inventory?.OpenInventory()",
            "journal?.OpenJournal()",
            "settings?.PauseGame()",
        ):
            self.assertIn(contract, source)

    def test_gameplay_canvas_throttles_boss_scans_and_reuses_touch_state(self):
        source = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumGameplayCanvasView.cs")
        self.assertIn("nextBossSearchAt = Time.unscaledTime + 1.5f", source)
        self.assertIn("private readonly bool[] touchPressed = new bool[11]", source)
        self.assertIn("touchPressed[10] = mobileInput.IsInteractHeld", source)
        self.assertIn("bool isPressed = touchPressed[i];", source)
        self.assertNotIn("bool[] pressed =", source)
        self.assertNotIn("pressed[i]", source)

    def test_gameplay_canvas_has_modal_aware_touch_visuals_and_safe_area_layout(self):
        source = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumGameplayCanvasView.cs")
        self.assertIn("ToSafeAreaAnchor", source)
        self.assertIn("mobileInput.IsLeftHandedLayout", source)
        self.assertIn("image.raycastTarget = false", source)
        self.assertIn("!IsAnyModalOpen()", source)
        router = read("Assets/EchoesOfTheRift/Runtime/Input/MobileTouchInput.cs")
        self.assertIn("uiReservedTopBand", router)
        self.assertIn("rawY >= 1f - uiReservedTopBand", router)

    def test_generated_scenes_attach_the_new_canvas_views(self):
        main_builder = read("Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs")
        validation_builder = read("Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs")
        self.assertIn("PremiumMainMenuCanvasView", main_builder)
        self.assertIn("PremiumGameplayCanvasView", validation_builder)

    def test_inventory_and_journal_use_live_scrollable_canvas_panels(self):
        view = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumInventoryJournalCanvasView.cs")
        for contract in (
            "ScrollRect",
            "VerticalLayoutGroup",
            "ContentSizeFitter",
            "inventoryData.InventoryChanged",
            "questLog.ProgressChanged",
            "inventoryData.GetItemDefinition",
            "inventoryOverlay.UseItemFromUI",
            "questLog.GetJournalLines()",
            "PremiumCanvasUIFactory.ApplySafeArea",
            "inventoryOverlay.IsOpen",
            "journalOverlay.IsOpen",
        ):
            self.assertIn(contract, view)

        inventory = read("Assets/EchoesOfTheRift/Runtime/UI/PlayerInventoryOverlay.cs")
        journal = read("Assets/EchoesOfTheRift/Runtime/UI/QuestJournalOverlay.cs")
        self.assertIn("InventoryData => inventory", inventory)
        self.assertIn("UseItemFromUI", inventory)
        self.assertIn("JournalData => questLog", journal)
        self.assertIn("if (PremiumInventoryJournalCanvasView.IsActive) return;", inventory)
        self.assertIn("if (PremiumInventoryJournalCanvasView.IsActive) return;", journal)

    def test_validation_scene_attaches_and_configures_premium_inventory_journal(self):
        source = read("Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs")
        self.assertIn("AddComponent<PremiumInventoryJournalCanvasView>()", source)
        self.assertIn("Configure(inventory, inventoryOverlay, questLog, questJournal)", source)

    def test_world_map_canvas_uses_discovered_regions_and_real_fast_travel(self):
        view = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumWorldMapCanvasView.cs")
        for contract in (
            "worldMap.Discovery.IsDiscovered",
            "worldMap.Discovery.IsLocationDiscovered",
            "worldMap.TryFastTravel(locationId)",
            "worldMap.OpenMapForRegion(regionId)",
            "worldMap.IsLoading",
            "ScrollRect",
            "VerticalLayoutGroup",
            "ContentSizeFitter",
            "PremiumCanvasUIFactory.ApplySafeArea",
        ):
            self.assertIn(contract, view)

        controller = read("Assets/EchoesOfTheRift/Runtime/World/WorldMapController.cs")
        for contract in (
            "public WorldDiscoveryState Discovery",
            "public WorldRegionDefinition[] Regions",
            "public WorldMapLocationDefinition[] Locations",
            "public string CurrentRegionId",
            "if (PremiumWorldMapCanvasView.IsActive) return;",
        ):
            self.assertIn(contract, controller)

    def test_validation_scene_attaches_and_configures_premium_world_map(self):
        source = read("Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs")
        self.assertIn("AddComponent<PremiumWorldMapCanvasView>()", source)
        self.assertIn("premiumMap.Configure(worldMap)", source)

    def test_crafting_and_shop_canvas_use_existing_transactions_and_catalogues(self):
        view = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumCraftingShopCanvasView.cs")
        for contract in (
            "crafting.Recipes",
            "crafting.CanCraft(recipe",
            "crafting.TryCraft(recipe)",
            "shop.StockItemIds",
            "shop.GetStockPrice(itemId)",
            "shop.CanPurchaseStockItem(itemId, price",
            "shop.TryPurchaseStockItem(itemId, price)",
            "shop.TryPurchaseOrEquipWeapon(weapon.WeaponId)",
            "shop.TryPurchaseOrEquipArmour(armour.ArmourId)",
            "shop.TryUpgradeEquippedWeaponInShop()",
            "shop.TryUpgradeEquippedArmourInShop()",
            "ScrollRect",
            "ContentSizeFitter",
            "transactionInProgress",
            "RunTransaction",
            "shop.InventoryData.Currency >= weapon.UnlockCost",
            "shop.InventoryData.Currency >= armour.UnlockCost",
            "GameLocale.IsRightToLeft ? new Vector2(0.03f, 0.18f)",
        ):
            self.assertIn(contract, view)
        self.assertNotIn("Time.unscaledTime + 0.4f", view)

        crafting = read("Assets/EchoesOfTheRift/Runtime/Crafting/PlayerCraftingController.cs")
        shop = read("Assets/EchoesOfTheRift/Runtime/Shops/PlayerEquipmentShopController.cs")
        self.assertIn("PremiumCraftingShopCanvasView.IsActive", crafting)
        self.assertIn("PremiumCraftingShopCanvasView.IsActive", shop)
        self.assertIn("Recipes =>", crafting)
        self.assertIn("TryPurchaseStockItem", shop)

    def test_crafting_shop_canvas_is_connected_and_mobile_controls_respect_modals(self):
        builder = read("Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs")
        self.assertIn("AddComponent<PremiumCraftingShopCanvasView>()", builder)
        self.assertIn("premiumCommerce.Configure(crafting, shopController, inventory)", builder)
        hud = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumGameplayCanvasView.cs")
        self.assertIn("crafting != null && crafting.IsOpen", hud)
        self.assertIn("shop != null && shop.IsOpen", hud)

    def test_diagnostics_canvas_uses_live_measurements_and_replaces_legacy_gui(self):
        view = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumDiagnosticsCanvasView.cs")
        for contract in (
            "diagnostics.DisplayedFps",
            "diagnostics.DisplayedFrameMilliseconds",
            "diagnostics.AllocatedMemoryBytes",
            "diagnostics.ReservedMemoryBytes",
            "diagnostics.ActiveEnemies",
            "diagnostics.ActiveBosses",
            "diagnostics.ActiveParticleSystems",
            "diagnostics.IsRegionLoading",
            "diagnostics?.SetVisible(false)",
        ):
            self.assertIn(contract, view)

        source = read("Assets/EchoesOfTheRift/Runtime/Diagnostics/PerformanceDiagnosticsOverlay.cs")
        self.assertIn("PremiumDiagnosticsCanvasView.IsActive", source)
        self.assertIn("public long AllocatedMemoryBytes", source)
        self.assertIn("public bool IsRegionLoading", source)

        builder = read("Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs")
        self.assertIn("AddComponent<PremiumDiagnosticsCanvasView>()", builder)
        self.assertIn("premiumDiagnostics.Configure(diagnostics)", builder)

        hud = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumGameplayCanvasView.cs")
        self.assertIn('"Open Diagnostics"', hud)
        self.assertIn("diagnostics.SetVisible(!diagnostics.IsVisible)", hud)

    def test_opening_cinematic_uses_premium_canvas_for_captions_skip_and_retry(self):
        view = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumOpeningCinematicCanvasView.cs")
        for contract in (
            "cinematic.SequenceElapsed",
            "cinematic.HasLoadError",
            "cinematic.IsLoading",
            "cinematic.LoadError",
            "SkipIntro",
            "RetryLoading",
            "PremiumCanvasUIFactory.ApplySafeArea",
            "captionPanel.SetActive(!loading && !error && !completing)",
            "skipButton.gameObject.SetActive(!loading && !error && !completing)",
            "loadingPanel.SetActive(loading && !error)",
            "errorPanel.SetActive(error && !loading)",
        ):
            self.assertIn(contract, view)

        controller = read("Assets/EchoesOfTheRift/Runtime/UI/OpeningCinematicController.cs")
        for contract in (
            "public float SequenceElapsed",
            "public bool HasLoadError",
            "public string LoadError",
            "public void SkipIntro()",
            "public void RetryLoading()",
            "if (PremiumOpeningCinematicCanvasView.IsActive) return;",
        ):
            self.assertIn(contract, controller)

        builder = read("Assets/EchoesOfTheRift/Editor/MainMenuSceneBuilder.cs")
        self.assertIn("AddComponent<PremiumOpeningCinematicCanvasView>()", builder)
        self.assertIn(".Configure(cinematic)", builder)

    def test_all_legacy_imgui_screens_are_suppressed_when_premium_canvas_is_active(self):
        legacy_guards = {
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
        for path, guard in legacy_guards.items():
            source = read(path)
            self.assertIn("private void OnGUI()", source, path)
            on_gui = source.split("private void OnGUI()", 1)[1]
            opening = on_gui.find("{")
            self.assertGreaterEqual(opening, 0, path)
            first_statement = on_gui[opening + 1:].lstrip().splitlines()[0].strip()
            self.assertEqual(first_statement, guard, path)

    def test_transformation_unlocks_show_a_timed_localized_hud_milestone_toast(self):
        hud = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumGameplayCanvasView.cs")
        controller = read("Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs")
        for contract in (
            "subscribedTransformations.FormUnlocked += HandleTransformationUnlocked",
            "subscribedTransformations.FormUnlocked -= HandleTransformationUnlocked",
            "BuildMilestoneToast()",
            '"Transformation Unlock Milestone Toast"',
            "NEW TRANSFORMATION UNLOCKED:",
            "definition.DisplayName",
            "milestoneToastUntil = Time.unscaledTime + 5.5f",
            "Time.unscaledTime >= milestoneToastUntil",
        ):
            self.assertIn(contract, hud)
        self.assertIn("public event System.Action<TransformationDefinition> FormUnlocked", controller)
        self.assertIn("FormUnlocked?.Invoke(forms[index])", controller)

        editmode = read("Assets/EchoesOfTheRift/Tests/EditMode/TransformationUnlockSaveTests.cs")
        self.assertIn("UnlockForm_EmitsOneMilestoneNotificationAndRestoreEmitsNone", editmode)

    def test_transformation_unlocks_show_a_timed_localized_hud_milestone_toast(self):
        hud = read("Assets/EchoesOfTheRift/Runtime/UI/PremiumGameplayCanvasView.cs")
        controller = read("Assets/EchoesOfTheRift/Runtime/Transformations/TransformationController.cs")
        for contract in (
            "subscribedTransformations.FormUnlocked += HandleTransformationUnlocked",
            "subscribedTransformations.FormUnlocked -= HandleTransformationUnlocked",
            "BuildMilestoneToast()",
            '"Transformation Unlock Milestone Toast"',
            "NEW TRANSFORMATION UNLOCKED:",
            "definition.DisplayName",
            "milestoneToastUntil = Time.unscaledTime + 5.5f",
            "Time.unscaledTime >= milestoneToastUntil",
        ):
            self.assertIn(contract, hud)
        self.assertIn("public event System.Action<TransformationDefinition> FormUnlocked", controller)
        self.assertIn("FormUnlocked?.Invoke(forms[index])", controller)

        editmode = read("Assets/EchoesOfTheRift/Tests/EditMode/TransformationUnlockSaveTests.cs")
        self.assertIn("UnlockForm_EmitsOneMilestoneNotificationAndRestoreEmitsNone", editmode)

    def test_legacy_hud_settings_and_touch_hints_are_suppressed_when_canvas_views_are_active(self):
        basic_hud = read("Assets/EchoesOfTheRift/Runtime/UI/BasicGameplayHUD.cs")
        touch_hints = read("Assets/EchoesOfTheRift/Runtime/UI/MobileTouchControlsOverlay.cs")
        settings = read("Assets/EchoesOfTheRift/Runtime/Settings/GameSettingsController.cs")
        self.assertIn("if (PremiumGameplayCanvasView.IsActive) return;", basic_hud)
        self.assertIn("if (PremiumGameplayCanvasView.IsActive) return;", touch_hints)
        self.assertIn("PremiumGameplayCanvasView.IsActive", settings)
        self.assertIn("PremiumMainMenuCanvasView.IsActive", settings)


if __name__ == "__main__":
    unittest.main()
