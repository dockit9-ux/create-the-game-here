import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionContentTests(unittest.TestCase):
    def test_item_definitions_expose_raw_arabic_and_english_names(self):
        source = read("Assets/EchoesOfTheRift/Runtime/Inventory/InventoryItemDefinition.cs")
        self.assertIn("public string DisplayNameArabic => displayNameArabic", source)
        self.assertIn("public string DisplayNameEnglish => displayNameEnglish", source)

    def test_each_region_has_a_distinct_damage_tuned_environmental_hazard(self):
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("CreateRegionalHazard(region, accent)", builder)
        for hazard in ("Verdant Spore Bloom Hazard", "Ember Lava Vent Hazard",
                       "Frostveil Ice Fissure Hazard", "Drowned Mire Toxic Pool Hazard",
                       "Hollow Citadel Rift Pulse Hazard"):
            self.assertIn(hazard, builder)
        runtime = read("Assets/EchoesOfTheRift/Runtime/World/EnvironmentalHazard.cs")
        self.assertIn("Configure(float damage, float interval)", runtime)
        self.assertIn("trigger.isTrigger = true", runtime)
        self.assertIn("health.CompareTag(\"Player\")", runtime)

    def test_village_sites_are_discoverable_in_all_five_regions(self):
        catalogue = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        for site in ("loc.verdant.willowhaven", "loc.ember.ashfall_camp",
                     "loc.frost.frostholm_refuge", "loc.mire.reedwater_landing",
                     "loc.citadel.last_vigil"):
            self.assertIn(site, catalogue)
        definition = read("Assets/EchoesOfTheRift/Runtime/World/WorldMapLocationDefinition.cs")
        controller = read("Assets/EchoesOfTheRift/Runtime/World/WorldMapController.cs")
        self.assertIn("Village", definition)
        self.assertIn("MapLocationKind.Village", controller)

    def test_each_village_has_rest_crafting_and_merchant_interactions(self):
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("CreateVillageSettlement(location, stone, shrineMaterial, flora, storyNpcs)", builder)
        self.assertIn("CampfireRestInteractable", builder)
        self.assertIn("CraftingStationInteractable", builder)
        self.assertIn("ShopkeeperInteractable", builder)
        self.assertIn("CreateHut(", builder)

    def test_map_supports_caves_dungeons_and_secrets(self):
        definitions = read("Assets/EchoesOfTheRift/Runtime/World/WorldMapLocationDefinition.cs")
        controller = read("Assets/EchoesOfTheRift/Runtime/World/WorldMapController.cs")
        for kind in ("Cave", "Dungeon", "Secret"):
            self.assertIn(kind, definitions)
            self.assertIn("MapLocationKind." + kind, controller)

    def test_each_region_has_bilingual_discoverable_points_of_interest(self):
        catalogue = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        site_ids = (
            "loc.verdant.rootbound_cavern", "loc.verdant.watchtower",
            "loc.ember.obsidian_mine", "loc.ember.ashen_forge",
            "loc.frost.blueglass_cavern", "loc.frost.windward_observatory",
            "loc.mire.sunken_ferry", "loc.mire.drowned_chapel",
            "loc.citadel.ashen_archive", "loc.citadel.void_vault",
        )
        for site_id in site_ids:
            self.assertIn(site_id, catalogue)
        self.assertGreaterEqual(catalogue.count("MapLocationKind.Cave"), 3)
        self.assertGreaterEqual(catalogue.count("MapLocationKind.Dungeon"), 3)
        self.assertGreaterEqual(catalogue.count("MapLocationKind.Secret"), 3)

    def test_boss_arenas_have_distinct_regional_graybox_identity(self):
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("CreateBossArena(region, stone, accent)", builder)
        self.assertIn("CreateArenaRing(", builder)
        for marker in ("Ember Arena Basalt Spike", "Frost Arena Ice Spire",
                       "Mire Arena Shallow Pool", "Citadel Arena Rift Sigil"):
            self.assertIn(marker, builder)

    def test_world_atmosphere_is_owned_only_by_the_committed_region(self):
        gameplay = read("godot/Scripts/GameplayController.cs")
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        self.assertNotIn('new WorldAtmosphere { Name = "WorldAtmosphere" }', gameplay)
        self.assertIn('AddChild(new WorldAtmosphere { Name = "WorldAtmosphere" });', world_builder)

    def test_campaign_choice_validation_rejects_missing_choice_ids_before_resolution(self):
        quest_service = read("godot/Scripts/Systems/QuestService.cs")
        self.assertIn("NarrativeChoiceCatalog.Choices.All(HasResolvedCampaignChoice)", quest_service)
        self.assertIn("private bool HasResolvedCampaignChoice(NarrativeChoiceDefinition? choice)", quest_service)
        self.assertIn("string.IsNullOrWhiteSpace(choice.Id)", quest_service)
        self.assertIn("string.IsNullOrWhiteSpace(optionId)", quest_service)
        self.assertIn("choice.Id, optionId, out _, out NarrativeChoiceOption? option", quest_service)

    def test_audio_manager_releases_native_generator_and_spatial_stream_references(self):
        audio = read("godot/Scripts/Systems/AudioManager.cs")
        start = audio.index("public override void _ExitTree()")
        end = audio.index("\n    }", start)
        exit_method = audio[start:end]
        self.assertIn("private static void ReleaseGeneratorPlayer(ref AudioStreamPlayer? player)", audio)
        self.assertIn("ShutdownAudioResources();", exit_method)
        start_shutdown = audio.index("public void ShutdownAudioResources()")
        end_shutdown = audio.index("public override void _ExitTree()", start_shutdown)
        shutdown = audio[start_shutdown:end_shutdown]
        self.assertEqual(shutdown.count("ReleaseGeneratorPlayer(ref _"), 4)
        self.assertIn("instance.Stream = null;", audio)
        self.assertIn("instance.Free();", audio)
        self.assertIn("player.Stream = null;", shutdown)
        self.assertIn("player.Free();", shutdown)
        self.assertIn("_spatialPlayers.Clear();", shutdown)
        self.assertIn("_spatialCueStreams.Clear();", shutdown)
        self.assertIn("public bool AudioResourcesReleased", audio)
        self.assertIn("AudioManager.Instance.ShutdownAudioResources();", read("godot/Scripts/Tests/TestRunner.cs"))
        self.assertIn("AudioManager.Instance.AudioResourcesReleased", read("godot/Scripts/Tests/TestRunner.cs"))
        self.assertNotIn("StopGeneratorPlayer(", audio)

    def test_gameplay_vertical_slice_runs_the_real_world_and_restores_runtime_snapshots(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        start = runner.index("private async Task<bool> TestGameplayVerticalSliceScene()")
        end = runner.index("private async Task<bool> TestCinematicMainMenuScene()", start)
        test = runner[start:end]
        self.assertIn('LoadUncachedTestScene("res://scenes/gameplay.tscn")', test)
        self.assertIn("stateBefore = state.Capture()", test)
        self.assertIn("worldBefore = world.Capture()", test)
        self.assertIn("questsBefore = quests.Capture()", test)
        self.assertIn("persistentBefore = persistent.Capture()", test)
        self.assertIn("inventoryBefore = InventoryService.Instance.Capture()", test)
        self.assertIn("progressionBefore = ProgressionService.Instance.Capture()", test)
        self.assertIn("InventoryService.Instance.Restore(inventoryBefore)", test)
        self.assertIn("ProgressionService.Instance.Restore(progressionBefore)", test)
        self.assertIn("loader.ActiveRegionId == \"verdant_reach\"", test)
        self.assertIn("activeWorld.EnvironmentReady", test)
        self.assertIn("heroMeshes.Any(mesh => mesh.Skin is not null)", test)
        self.assertIn("enemyCount >= 4 && bossCount >= 1", test)
        self.assertIn("npcCount >= 1 &&", test)
        self.assertIn("shopkeeperCount >= 1 &&", test)
        self.assertIn("mobileControls is not null", test)
        self.assertIn("player.BeginTransformationSequence(testForm);", test)
        self.assertIn("string[] transformationForms", test)
        self.assertIn("Actors.TransformationCinematicDirector", test)
        self.assertIn("director.IsRunning", test)
        self.assertIn("completedNaturally", test)
        self.assertIn("cameraRestored", test)
        self.assertIn("transformationCommitted &= formAccepted", test)
        self.assertIn("player.SkipTransformationCinematic();", test)
        self.assertIn("combat.StartAttack(heavy: false)", test)
        self.assertIn("combatTarget.Health < healthBeforeAttack", test)
        self.assertIn("dialogueNpc.Interact(player)", test)
        self.assertIn("dialogueNpc.CloseDialogue();", test)
        self.assertIn("TryOfferPendingNarrativeChoice()", read("godot/Scripts/World/NpcDialogueController.cs"))
        self.assertIn("completed chapter quest", test)
        self.assertIn("completionDialogueAdvanced", test)
        self.assertIn("CampaignChoice_choice_verdant_root_memory_preserve_roots", test)
        self.assertIn("TryOfferPendingNarrativeChoice()", read("godot/Scripts/World/NpcDialogueController.cs"))
        self.assertIn("TryRecordStoryChoice", read("godot/Scripts/World/NpcDialogueController.cs"))
        self.assertIn("CampaignChoiceLandmark_verdant_reach", test)
        self.assertIn("integrated_campaign_choice_flows_through_alen_dialogue_and_updates_verdant_landmark", runner)
        self.assertIn("merchant.Interact(player)", test)
        self.assertIn("ShopService.Instance.CloseShop();", test)
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("integrated_vertical_slice_completes_transform_melee_hit_npc_dialogue_and_merchant_shop_loops", runner)
        self.assertIn('weapon.greatsword', runner)
        self.assertIn('CastAbility("earthbreaker")', runner)
        self.assertIn("BossSecondPhaseTransition", runner)
        self.assertIn("BossFinalPhaseTransition", runner)
        self.assertIn("integrated_vertical_slice_tests_greatsword_earthbreaker_and_two_boss_phase_transitions", runner)

        self.assertIn('AudioManager.Instance.CurrentMusicState == "boss"', test)
        self.assertIn('AudioManager.Instance.CurrentMusicState == "explore"', test)
        self.assertIn("survivingGameplayNodes", test)
        self.assertIn("[EOTR][VERTICAL_SLICE_SURVIVOR]", test)
        self.assertIn("[EOTR][VERTICAL_SLICE]", test)
        self.assertIn("gameplay.QueueFree()", test)
        self.assertIn("[EOTR][VERTICAL_SLICE_TEARDOWN]", test)
        self.assertIn("world.Restore(worldBefore)", test)
        self.assertIn("quests.Restore(questsBefore)", test)
        self.assertIn("persistent.Restore(persistentBefore)", test)
        self.assertIn("state.Restore(stateBefore)", test)
        self.assertIn("Engine.MaxFps = maxFpsBefore", test)
        self.assertIn("GetTree().Paused = pausedBefore", test)

    def test_cinematic_main_menu_scene_loads_original_world_and_hero_with_mobile_ui(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        start = runner.index("private async Task<bool> TestCinematicMainMenuScene()")
        end = runner.index("private async Task<bool> TestMainMenuControllerRuntime()", start)
        test = runner[start:end]
        self.assertIn('LoadUncachedTestScene("res://scenes/main_menu.tscn")', test)
        self.assertIn("OriginalVerdantReachMenuEnvironment", test)
        self.assertIn("OriginalRiftAwakeningHero", test)
        self.assertIn("FindDescendants<Camera3D>(backdrop)", test)
        self.assertIn("FindDescendants<WorldEnvironment>(backdrop)", test)
        self.assertIn("AetherForestMotes", test)
        self.assertIn("MenuHeroAnimationDriver", test)
        self.assertIn("AncientSourceOrb_", test)
        self.assertIn("heroMeshes.Any(mesh => mesh.Skin is not null)", test)
        self.assertIn("requiredButtons.All(buttons.ContainsKey)", test)
        self.assertIn("AudioManager.Instance.CurrentMusicState == \"menu\"", test)
        self.assertIn("[EOTR][MENU_STAGE_TEARDOWN]", test)
        self.assertIn("remainingMenuNodes == 0", test)
        scene = read("godot/scenes/main_menu.tscn")
        self.assertIn('path="res://Scripts/UI/MainMenuBackdrop.cs"', scene)
        self.assertIn('path="res://Scripts/UI/MainMenuController.cs"', scene)
        controller = read("godot/Scripts/UI/MainMenuController.cs")
        self.assertIn("LocaleService.Instance.LanguageChanged += RefreshText;", controller)
        self.assertIn("public override void _ExitTree()", controller)
        self.assertIn("LocaleService.Instance.LanguageChanged -= RefreshText;", controller)

    def test_production_player_scene_contains_no_legacy_visual_blockouts(self):
        scene = read("godot/scenes/actors/player.tscn")
        self.assertIn('[node name="Visual" type="Node3D" parent="."]', scene)
        self.assertIn('[node name="CollisionShape3D" type="CollisionShape3D" parent="."]', scene)
        self.assertNotIn('[node name="BodyMesh" type="MeshInstance3D"', scene)
        self.assertNotIn('[node name="Head" type="MeshInstance3D"', scene)
        self.assertNotIn("CapsuleMesh_player", scene)
        self.assertNotIn("SphereMesh_head", scene)

    def test_godot_map_location_creation_converts_unity_euler_degrees_to_radians(self):
        source = read("godot/Scripts/Core/GameCatalog.cs")
        self.assertIn("Mathf.DegToRad(safeEuler.X)", source)
        self.assertIn("Mathf.DegToRad(safeEuler.Y)", source)
        self.assertIn("Mathf.DegToRad(safeEuler.Z)", source)
        self.assertIn("Quaternion.FromEuler(safeEulerRadians)", source)

    def test_region_catalogue_keeps_all_five_regions(self):
        catalogue = read("Assets/EchoesOfTheRift/Editor/GameDataBootstrapper.cs")
        for region in ("VerdantReach", "EmberScar", "Frostveil", "DrownedMire", "HollowCitadel"):
            self.assertIn('"' + region + '"', catalogue)

    def test_generated_scenes_place_the_new_cave_dungeon_and_secret_landmarks(self):
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("CreatePointOfInterest(location", builder)
        self.assertIn("Cave Shadow - Placeholder", builder)
        self.assertIn("Sealed Door - Placeholder", builder)
        self.assertIn("Secret Obelisk - Placeholder", builder)
        self.assertIn("CreateDiscoveryMarker(location)", builder)

    def test_each_region_receives_distinct_enemy_archetypes_and_resources(self):
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("CreateRegionalEncounters(region)", builder)
        self.assertIn("ConfigureArchetype(archetype)", builder)
        self.assertIn("ConfigureVariant(shell, glow, visualScale, flying)", builder)
        self.assertIn("visualRoot.transform.SetParent(enemy.transform, false)", builder)
        self.assertIn("enemy.AddComponent<CharacterController>()", builder)
        for archetype in ("BasicMelee", "Ambush", "Heavy", "RiftCorrupted", "Ranged", "Flying", "RoamingCreature", "Magical", "Elite"):
            self.assertIn("EnemyArchetype." + archetype, builder)
        self.assertIn("CreateRegionalResources(region, items, accent, flora)", builder)
        self.assertIn("CreateRegionalDeposit(region, items, stone)", builder)
        self.assertIn("verdant.rock.cave.iron", builder)
        self.assertIn("ember.rock.crater.core", builder)
        self.assertIn("frost.deposit.glacial.essence", builder)
        self.assertIn("mire.deposit.ancient.shard", builder)
        self.assertIn("citadel.deposit.void.shard", builder)

    def test_region_deposits_find_the_player_persistent_state_before_restore(self):
        destructible = read("Assets/EchoesOfTheRift/Runtime/World/DestructibleWorldObject.cs")
        self.assertIn('GameObject.FindGameObjectWithTag("Player")', destructible)
        self.assertIn("worldState.IsObjectDestroyed(persistentId)", destructible)


    def test_live_population_smoke_tests_flush_physics_and_render_deletions_between_regions(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        start = runner.index('var populationHost = new Node3D { Name = "PopulationAcceptance_"')
        end = runner.index('string[] enemyClips =', start)
        cleanup = runner[start:end]
        self.assertIn("populationHost.QueueFree()", cleanup)
        self.assertIn("SceneTree.SignalName.ProcessFrame", cleanup)
        self.assertIn("SceneTree.SignalName.PhysicsFrame", cleanup)
        self.assertNotIn("populationHost.Free()", cleanup)

    def test_actor_art_pipeline_keeps_the_original_fbx_rig_as_the_generated_scene_root(self):
        plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        start = plugin.index("private int BuildActorScenes()")
        end = plugin.index("private bool ValidateActorInstance", start)
        builder = plugin[start:end]
        self.assertIn("instance is not Node3D originalRoot", builder)
        self.assertIn("root = originalRoot", builder)
        self.assertIn('root.Name = "OriginalRiggedVisual"', builder)
        self.assertIn("SetOwnerRecursively(root, root)", builder)
        self.assertNotIn("root.AddChild(visual)", builder)
        self.assertNotIn("root = new Node3D", builder)

    def test_original_rig_acceptance_releases_the_imported_subtree_through_its_owner(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        visual = read("godot/Scripts/Actors/OriginalActorVisual.cs")
        self.assertIn("private async Task<bool> TestOriginalRiggedActorScene(", runner)
        self.assertEqual(runner.count("Check(await TestOriginalRiggedActorScene("), 4)
        start = runner.index("private async Task<bool> TestOriginalRiggedActorScene(")
        end = runner.index("private bool TestGeneratedHeroScene", start)
        method = runner[start:end]
        self.assertIn("visual.ReleaseOriginalScene(immediate: true)", method)
        self.assertIn("importedRootId != 0 && !GodotObject.IsInstanceIdValid(importedRootId)", method)
        self.assertIn("importedRootReleasedImmediately", method)
        self.assertIn("importedRigHierarchyInsideTree", method)
        self.assertIn("hasNestedOriginalRigWrapper", method)
        self.assertIn('GetNodeOrNull<Node3D>("OriginalRiggedVisual")', method)
        self.assertIn("host.QueueFree()", method)
        self.assertLess(method.index("visual.ReleaseOriginalScene(immediate: true)"), method.index("host.QueueFree()"))
        self.assertIn("SceneTree.SignalName.ProcessFrame", method)
        self.assertIn("SceneTree.SignalName.PhysicsFrame", method)
        self.assertIn("GodotObject.IsInstanceIdValid(node.Id)", method)
        self.assertNotIn("node.Free()", method)
        self.assertNotIn("host.Free()", method)
        self.assertIn("private static void ReleaseAnimationCaches(Node root)", runner)
        cleanup = runner[runner.index("private static void ReleaseAnimationCaches(Node root)"):]
        self.assertIn("actorAnimationPlayerIds.Contains(player.GetInstanceId())", cleanup)
        self.assertIn("private bool _animationTargetsReleased;", visual)
        self.assertIn("if (_animationTargetsReleased)", visual)
        self.assertIn("_animationTargetsReleased = true", visual)
        exit_start = visual.index("public override void _ExitTree()")
        exit_end = visual.index("private static string CanonicalClipName", exit_start)
        exit_method = visual[exit_start:exit_end]
        self.assertIn("ReleaseAnimationTargets()", exit_method)
        self.assertIn("_animationPlayer = null", exit_method)
        self.assertIn("_importedRoot = null", exit_method)
        self.assertNotIn("ReleaseOriginalScene(", exit_method)
        self.assertNotIn("QueueFree()", exit_method)
        self.assertNotIn("Free()", exit_method)

    def test_ik_diagnostics_never_request_paths_from_detached_nodes(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("private static string SafeNodePath(Node? node)", runner)
        self.assertIn("SafeNodePath(leftHandModifier.GetParent())", runner)
        self.assertIn("SafeNodePath(rightHandModifier.GetParent())", runner)
        self.assertIn("SafeNodePath(heroSkeleton)", runner)
        self.assertNotIn("leftHandModifier.GetParent()?.GetPath()", runner)
        self.assertNotIn("rightHandModifier.GetParent()?.GetPath()", runner)
        self.assertNotIn("measuredSkeleton={heroSkeleton.GetPath()}", runner)
    def test_shutdown_audits_live_nodes_that_left_the_scene_tree(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("StartDetachedNodeAudit(GetTree())", runner)
        self.assertIn("SceneTree.SignalName.NodeAdded", runner)
        self.assertIn("SceneTree.SignalName.NodeRemoved", runner)
        self.assertIn("GodotObject.IsInstanceIdValid(item.Key)", runner)
        self.assertIn("[EOTR][DETACHED_NODE_AUDIT]", runner)
        self.assertIn("[EOTR][DETACHED_NODE_SURVIVOR]", runner)
        self.assertIn("ReportDetachedNodeAudit(tree)", runner)
    def test_disabled_off_tree_validation_blockouts_are_freed_immediately(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        start = runner.index("var disabledRiftBlockout = new Validation.ProceduralRiftCreatureBlockout();")
        end = runner.index("var creatureBlockout =", start)
        validation = runner[start:end]
        self.assertIn("disabledRiftBlockout.Free();", validation)
        self.assertIn("disabledWarriorBlockout.Free();", validation)
        self.assertLess(validation.index('"procedural_art_blockouts_are_disabled_by_default"'), validation.index("disabledRiftBlockout.Free();"))
        self.assertLess(validation.index("disabledRiftBlockout.Free();"), validation.index("disabledWarriorBlockout.Free();"))

    def test_imported_environment_fixtures_enter_physics_tree_before_deepest_first_release(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        helper_start = runner.index("private async Task AttachImportedFixtureForPhysics(Node root)")
        helper_end = runner.index("private static IEnumerable<T> FindDescendants<T>", helper_start)
        helper = runner[helper_start:helper_end]
        self.assertIn("AddChild(host);", helper)
        self.assertIn("host.AddChild(root);", helper)
        self.assertIn("SceneTree.SignalName.PhysicsFrame", helper)
        self.assertIn("WorldBuilder.ReleaseImportedArtHierarchy(spatial, host)", helper)
        self.assertIn("await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame)", helper)
        self.assertIn("fixtureIds.Count(GodotObject.IsInstanceIdValid)", helper)
        self.assertIn("host.Free();", helper)
        for name, end in [
            ("private async Task<bool> TestOriginalEnvironmentShaderImport(string resourcePath)", "private async Task<bool> TestExpandedRegionArchitectureCollisionImports()"),
            ("private async Task<bool> TestExpandedRegionArchitectureCollisionImports()", "private async Task<bool> TestMireHutArchitectureCollisionImport()"),
            ("private async Task<bool> TestMireHutArchitectureCollisionImport()", "private async Task<bool> TestStaticModelImport("),
            ("private async Task<bool> TestStaticModelImport(string resourcePath)", "private bool TestFullSkillTreeModifiers()"),
            ("private async Task<bool> TestGeneratedRegionArt(", "private static void ReleaseAnimationCaches"),
        ]:
            method_start = runner.index(name)
            method_end = runner.index(end, method_start)
            method = runner[method_start:method_end]
            self.assertIn("AttachImportedFixtureForPhysics(", method)
            self.assertIn("ReleaseAttachedImportedFixture(", method)
            self.assertNotIn("ReleaseOffTreeImportedFixture(", method)

    def test_world_unload_detaches_navigation_before_queueing_the_art_scene(self):
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        loader = read("godot/Scripts/World/WorldRegionLoader.cs")
        self.assertIn("public bool PrepareForUnload()", world_builder)
        self.assertIn("builder.PrepareForRelease()", world_builder)
        release = world_builder[world_builder.index("public bool PrepareForUnload()"):world_builder.index("private void OnCampaignStoryChoiceRecorded")]
        self.assertIn("Node3D? importedRoot = _originalArtRoot;", release)
        self.assertIn("ReleaseImportedArtHierarchy(importedRoot, this)", release)
        normalize_start = world_builder.index("public static int ValidateImportedArtHierarchy(")
        normalize_end = world_builder.index("public static bool ReleaseImportedArtHierarchy(", normalize_start)
        normalize = world_builder[normalize_start:normalize_end]
        self.assertIn("node is MeshInstance3D || node is StaticBody3D", normalize)
        self.assertIn("nestedCollisionBodies", normalize)
        self.assertIn("hierarchyPreserved=True", normalize)
        self.assertIn("minimumResidentGeometry = _region.Id == \"verdant_reach\" ? 3 : 2", world_builder)
        self.assertIn("RegionSceneCatalog.HasSpatialChunks(_region.Id)", world_builder)
        self.assertNotIn("Reparent(", normalize)
        self.assertNotIn(".Owner =", normalize)
        self.assertNotIn(".Owner =", normalize)
        self.assertNotIn("RemoveChild(", normalize)
        self.assertLess(release.index("builder.PrepareForRelease()"), release.index("ReleaseImportedArtHierarchy(importedRoot, this)"))
        start = world_builder.index("public static bool ReleaseImportedArtHierarchy(")
        end = world_builder.index("private void Fail(string reason)", start)
        release_helper = world_builder[start:end]
        self.assertNotIn("ReleaseImportedChildrenDeepestFirst", release_helper)
        self.assertIn("SceneTree? tree = importedRoot.IsInsideTree() ? importedRoot.GetTree() : null;", release_helper)
        self.assertLess(
            release_helper.index("SceneTree? tree = importedRoot.IsInsideTree()"),
            release_helper.index("importedRoot.QueueFree();"))
        self.assertIn("ownerCanRunDeferredSweep", release_helper)
        self.assertIn("canScheduleSweep && tree is not null", release_helper)
        self.assertIn("importedRoot.QueueFree();", release_helper)
        self.assertIn("importedRoot.IsQueuedForDeletion()", release_helper)
        self.assertIn("tree.CreateTimer(.05)", release_helper)
        self.assertIn("importedNode.GetParent() is not null", release_helper)
        self.assertNotIn("Reparent(", release_helper)
        self.assertNotIn("parent.RemoveChild(importedRoot)", release_helper)
        self.assertNotIn("importedRoot.Free()", release_helper)
        self.assertIn("FindDescendants<Node>(importedRoot)", release_helper)
        self.assertNotIn("parent.RemoveChild(child)", release_helper)
        self.assertNotIn("child.Free()", release_helper)
        self.assertNotIn("DescendantsDeepestFirst", world_builder)
        orphan_sweep_start = release_helper.index("orphanSweep.Timeout +=")
        orphan_sweep_end = release_helper.index("bool rootQueued =", orphan_sweep_start)
        orphan_sweep = release_helper[orphan_sweep_start:orphan_sweep_end]
        self.assertIn("importedNode.GetParent() is not null", orphan_sweep)
        self.assertIn("importedNode.QueueFree()", orphan_sweep)
        self.assertLess(
            orphan_sweep.index("importedNode.GetParent() is not null"),
            orphan_sweep.index("importedNode.QueueFree()"))
        swap_start = loader.index("if (_activeRegionRoot is not null && GodotObject.IsInstanceValid(_activeRegionRoot))")
        swap_end = loader.index("_activeRegionRoot = readyRegion", swap_start)
        swap = loader[swap_start:swap_end]
        self.assertLess(swap.index("PrepareRegionForRelease(_activeRegionRoot)"), swap.index("_activeRegionRoot.QueueFree()"))
        self.assertIn("PrepareRegionForRelease(_candidateRegionRoot)", loader)
        self.assertIn("PrepareRegionForRelease(_activeRegionRoot)", loader)
        loader_exit_start = loader.index("public override void _ExitTree()")
        loader_exit_end = loader.index("public bool LoadCurrentRegion()", loader_exit_start)
        loader_exit = loader[loader_exit_start:loader_exit_end]
        self.assertIn("ownerIsExiting: true", loader_exit)
        self.assertIn("PrepareForTreeExit()", loader)
        self.assertIn("public bool PrepareForShutdown()", loader)
        shutdown_start = loader.index("public bool PrepareForShutdown()")
        shutdown_end = loader.index("private static bool PrepareRegionForRelease", shutdown_start)
        shutdown = loader[shutdown_start:shutdown_end]
        self.assertIn("PrepareRegionForRelease(_candidateRegionRoot)", shutdown)
        self.assertIn("PrepareRegionForRelease(_activeRegionRoot)", shutdown)
        gameplay = read("godot/Scripts/GameplayController.cs")
        self.assertIn("WorldExitCoordinator", gameplay)
        self.assertIn("exitCoordinator.TreeExiting", gameplay)
        self.assertIn("regionLoader.PrepareForShutdown()", gameplay)
        tree_exit_start = world_builder.index("public bool PrepareForTreeExit()")
        tree_exit_end = world_builder.index("private void OnCampaignStoryChoiceRecorded", tree_exit_start)
        tree_exit = world_builder[tree_exit_start:tree_exit_end]
        self.assertIn("builder.PrepareForRelease()", tree_exit)
        self.assertIn("collision.CollisionLayer = 0;", tree_exit)
        self.assertIn("collision.CollisionMask = 0;", tree_exit)
        self.assertIn("ReleaseImportedArtHierarchy(importedRoot, this)", tree_exit)

    def test_region_release_detaches_the_navigation_surface_before_scene_tree_exit(self):
        builder = read("godot/Scripts/World/RegionalNavigationBuilder.cs")
        start = builder.index("public bool PrepareForRelease()")
        end = builder.index("public bool HasReleasedSourceReferences", start)
        release = builder[start:end]
        self.assertLess(release.index("_navigationRegion.Enabled = false"), release.index("_navigationRegion.NavigationMesh = null"))
        self.assertLess(release.index("_navigationRegion.NavigationMesh = null"), release.index("_geometryRoot = null"))
        self.assertIn("public override void _ExitTree()", builder)
        self.assertIn("PrepareForRelease();", builder)

    def test_navigation_release_disables_jolt_shapes_before_dropping_the_fbx_root(self):
        builder = read("godot/Scripts/World/RegionalNavigationBuilder.cs")
        start = builder.index("public bool PrepareForRelease()")
        end = builder.index("public override void _ExitTree()", start)
        release = builder[start:end]
        self.assertIn("DisableImportedCollision(_geometryRoot)", release)
        self.assertLess(release.index("DisableImportedCollision(_geometryRoot)"), release.index("_geometryRoot = null"))
        self.assertIn("collisionShape.Disabled = true;", builder)
        self.assertIn("staticBody.CollisionLayer = 0;", builder)
        self.assertIn("staticBody.CollisionMask = 0;", builder)

    def test_navigation_bake_test_disables_physics_and_waits_for_a_physics_tick_before_free(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        start = runner.index("private async Task<bool> TestNavigationMeshBakingAndPathfinding()")
        end = runner.index("private async Task<bool> TestFiveAuthoredRegionNavigationBakes()", start)
        method = runner[start:end]
        self.assertIn("region.Enabled = false;", method)
        self.assertIn("region.NavigationMesh = null;", method)
        self.assertIn("shape.Disabled = true;", method)
        self.assertIn("body.CollisionLayer = 0;", method)
        self.assertIn("body.CollisionMask = 0;", method)
        self.assertIn("await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame)", method)
        self.assertLess(method.index("shape.Disabled = true;"), method.index("region.QueueFree();"))
        self.assertLess(method.index("body.CollisionLayer = 0;"), method.index("region.QueueFree();"))

    def test_navigation_builder_releases_imported_art_and_collision_source_references(self):
        builder = read("godot/Scripts/World/RegionalNavigationBuilder.cs")
        self.assertIn("public bool PrepareForRelease()", builder)
        self.assertIn("_navigationRegion.Enabled = false;", builder)
        self.assertIn("_navigationRegion.NavigationMesh = null;", builder)
        self.assertIn("_geometryRoot = null;", builder)
        self.assertIn("_sourceGeometryData = null;", builder)
        self.assertIn("_navigationMesh = null;", builder)
        self.assertIn("public override void _ExitTree()", builder)
        self.assertIn("_navigationRegion = null;", builder)
        self.assertIn("public bool HasReleasedSourceReferences", builder)
        start = builder.index("NavigationServer3D.BakeFromSourceGeometryDataAsync(")
        end = builder.index("GD.Print(", start)
        dispatch = builder[start:end]
        self.assertIn("_geometryRoot = null;", dispatch)
        self.assertIn("_sourceGeometryData = null;", dispatch)
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("builder.HasReleasedSourceReferences", runner)
        self.assertIn("regional_navigation_builder_releases_imported_source_references_", runner)

    def test_regional_composition_teardown_checks_every_descendant_instance(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        start = runner.index("private async Task<bool> TestRegionalWorldActivityComposition()")
        end = runner.index("private async Task<bool> TestBossPhaseTransitionFeedback()", start)
        method = runner[start:end]
        self.assertIn("FindDescendants<Node>(parent)", method)
        self.assertIn("ulong[] compositionNodeIds", method)
        self.assertIn("compositionNodeIds.Count(GodotObject.IsInstanceIdValid)", method)
        self.assertIn("await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame)", method)
        self.assertIn("[EOTR][COMPOSITION_TEARDOWN]", method)
        self.assertIn("composedDescendantsReleased", method)
        self.assertIn("linkedQuestActivated && parentReleased && composedDescendantsReleased", method)

    def test_hero_fbx_import_disposes_the_entire_instantiated_scene_hierarchy(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        start = runner.index("private async Task<bool> TestHeroAssetImport(")
        end = runner.index("private bool TestPlayerSceneDependencies()", start)
        method = runner[start:end]
        self.assertIn("FindDescendants<Node>(model)", method)
        self.assertIn("ulong[] modelNodeIds", method)
        self.assertIn("model.Free()", method)
        self.assertIn("modelNodeIds.Count(GodotObject.IsInstanceIdValid)", method)
        self.assertIn("[EOTR][HERO_SCENE_TEARDOWN]", method)
        self.assertIn("modelAcceptancePassed && modelHierarchyReleased", method)

    def test_region_navigation_fixtures_dispose_all_imported_art_nodes(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        start = runner.index("private async Task<bool> TestFiveAuthoredRegionNavigationBakes()")
        end = runner.index("private bool TestPoolReuse()", start)
        method = runner[start:end]
        self.assertIn("FindDescendants<Node>(host)", method)
        self.assertIn("var regionNodes = FindDescendants<Node>(host)", method)
        self.assertIn("builder.PrepareForRelease()", method)
        self.assertIn("WorldBuilder.ValidateImportedArtHierarchy(artRoot)", method)
        self.assertIn("ulong[] importedArtNodeIds = FindDescendants<Node>(artRoot)", method)
        self.assertIn("WorldBuilder.ReleaseImportedArtHierarchy(artRoot, host)", method)
        self.assertIn("importedArtHierarchyReleased && remainingImportedArtNodes == 0", method)
        self.assertIn("importedArtNodeIds.Contains(node.Id)", method)
        self.assertIn("survivingImportedArtNodes.Length", method)
        self.assertIn("[EOTR][NAV_ART_ROOT_SURVIVOR]", method)
        self.assertIn("parentValid={GodotObject.IsInstanceIdValid(survivor.ParentId)}", method)
        self.assertIn("ownerValid={GodotObject.IsInstanceIdValid(survivor.OwnerId)}", method)
        self.assertIn("[EOTR][NAV_ART_ROOT_TEARDOWN]", method)
        self.assertIn("host.QueueFree()", method)
        self.assertLess(method.index("builder.PrepareForRelease()"), method.index("WorldBuilder.ReleaseImportedArtHierarchy(artRoot, host)"))
        self.assertIn("remainingRegionNodes == 0", method)
        self.assertNotIn("survivor.Reference.Free()", method)
        self.assertIn("authored_region_navigation_fixture_", method)
        self.assertIn("await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame)", method)

    def test_generated_region_scene_pipeline_flattens_fbx_meshes_and_collision_before_pack(self):
        plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        for method_name, end_marker in [
            ("private bool BuildVerdantReachScene()", "private bool BuildAdditionalRegionScene("),
            ("private bool BuildAdditionalRegionScene(RegionArtSpec region)", "private bool BuildAdditionalRegionChunkScenes("),
            ("private bool BuildAdditionalRegionChunkScenes(RegionArtSpec region)", "private static int CreateOriginalTerrainColliders("),
        ]:
            start = plugin.index(method_name)
            end = plugin.index(end_marker, start)
            method = plugin[start:end]
            self.assertIn("AppendFlattenedGeometry(", method)
            self.assertNotIn("root.AddChild(lod)", method)
            self.assertNotIn("root.AddChild(collisionRoot)", method)
            self.assertNotIn("root.AddChild(lodSource)", method)

        flatten_start = plugin.index("private static bool AppendFlattenedGeometry(")
        flatten_end = plugin.index("private static void AddLodMarker(", flatten_start)
        flatten = plugin[flatten_start:flatten_end]
        self.assertIn("source.Duplicate(0)", flatten)
        self.assertIn("ComposeSourceTransform(source, sourceRoot)", flatten)
        self.assertIn("destinationRoot.AddChild(copy)", flatten)
        self.assertIn("SetOwnerRecursively(copy, destinationRoot)", flatten)

        collision_start = plugin.index("private static int CreateOriginalTerrainColliders(")
        collision_end = plugin.index("private static StaticBody3D? FindNearestStaticBodyAncestor(", collision_start)
        collision = plugin[collision_start:collision_end]
        self.assertIn("sourceBody.CollisionLayer", collision)
        self.assertIn("sourceBody.CollisionMask", collision)
        self.assertIn("sourceShape.Shape", collision)
        self.assertIn("ComposeSourceTransform(sourceBody, sourceRoot)", collision)
        self.assertNotIn("RemoveChild(", collision)
        self.assertNotIn("Reparent(", plugin)

        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        self.assertIn("nestedVisualMeshes", world_builder)
        self.assertIn("ValidateImportedArtHierarchy(artRoot)", world_builder)

    def test_generated_region_art_fixture_normalizes_nested_fbx_leaves_before_tree_entry(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        start = runner.index("private async Task<bool> TestGeneratedRegionArt(")
        end = runner.index("private static void ReleaseAnimationCaches(Node root)", start)
        method = runner[start:end]
        self.assertIn("WorldBuilder.ValidateImportedArtHierarchy(spatial)", method)
        self.assertLess(
            method.index("WorldBuilder.ValidateImportedArtHierarchy(spatial)"),
            method.index("AttachImportedFixtureForPhysics(runtimeInstance)"))
        self.assertIn("validatedLeaves >= 3", method)
        self.assertIn("minimumResidentGeometry = streamedLod0Expected ? 2 : 3", method)

    def test_off_tree_player_scene_dependency_fixture_is_freed_without_scene_tree_queue(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        start = runner.index("private bool TestPlayerSceneDependencies()")
        end = runner.index("private async Task<bool> TestOriginalEnvironmentShaderImport", start)
        method = runner[start:end]
        self.assertIn("FindDescendants<Node>(instance)", method)
        self.assertIn("ulong[] instanceNodeIds", method)
        self.assertIn("instance.Free();", method)
        self.assertNotIn("instance.QueueFree()", method)
        self.assertIn("instanceNodeIds.Count(GodotObject.IsInstanceIdValid)", method)
        self.assertIn("[EOTR][PLAYER_SCENE_TEARDOWN]", method)
        self.assertIn("dependenciesValid && playerSceneSurvivors == 0", method)

    def test_actor_exit_tree_clears_animation_targets_without_double_freeing_the_parented_rig(self):
        visual = read("godot/Scripts/Actors/OriginalActorVisual.cs")
        exit_start = visual.index("public override void _ExitTree()")
        exit_end = visual.index("private static string CanonicalClipName", exit_start)
        exit_method = visual[exit_start:exit_end]
        self.assertIn("ReleaseAnimationTargets()", exit_method)
        self.assertIn("_animationPlayer = null", exit_method)
        self.assertIn("_importedRoot = null", exit_method)
        self.assertNotIn("ReleaseOriginalScene(", exit_method)
        self.assertNotIn("QueueFree()", exit_method)
        self.assertNotIn("Free()", exit_method)


if __name__ == "__main__":
    unittest.main()
