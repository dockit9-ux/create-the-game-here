import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class HeroAnimationTeardownTests(unittest.TestCase):
    def test_animation_driver_stops_all_writers_before_exiting_imported_rig(self):
        source = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        self.assertIn("public bool StopForSceneTeardown()", source)
        self.assertIn("_animationTree.Active = false", source)
        self.assertIn("_animationPlayer.Stop()", source)
        self.assertIn("StopWeaponTrails()", source)
        self.assertIn("_footPlacementModifier.Influence = 0f", source)
        self.assertIn("modifier.Influence = 0f", source)
        self.assertIn("public override void _ExitTree()", source)

    def test_hero_acceptance_waits_for_deferred_fbx_scene_detachment(self):
        source = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("animationDriver.StopForSceneTeardown()", source)
        self.assertIn("QueueFreeTestFixture(model)", source)
        self.assertIn("await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame)", source)
        self.assertIn("await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame)", source)
        self.assertNotIn("            model.Free();\n        }\n    }\n\n    private bool TestPlayerSceneDependencies()", source)

    def test_original_actor_visual_releases_packed_scene_wrapper_after_instantiate(self):
        source = read("godot/Scripts/Actors/OriginalActorVisual.cs")
        self.assertIn("PackedScene? packed = ResourceLoader.Load<PackedScene>(path)", source)
        self.assertIn("instance = packed?.Instantiate()", source)
        self.assertIn("packed?.Dispose()", source)
        self.assertLess(source.index("instance = packed?.Instantiate()"), source.index("packed?.Dispose()"))

    def test_original_actor_visual_clears_animation_path_caches_before_tree_detach(self):
        source = read("godot/Scripts/Actors/OriginalActorVisual.cs")
        self.assertIn("public void ReleaseForSceneTeardown()", source)
        self.assertIn("TeardownRootFreeAttempts", source)
        self.assertIn("TeardownRootsAlreadyQueued", source)
        self.assertIn("TeardownRootsStillValidAfterFree", source)
        self.assertIn("TeardownAnimationPlayersStillValidAfterFree", source)
        self.assertIn("Node3D? importedRoot = _importedRoot;", source)
        self.assertIn("FindDescendants<Node>(importedRoot).ToArray()", source)
        self.assertIn("OfType<AnimationPlayer>().ToArray()", source)
        self.assertIn("OfType<BoneAttachment3D>().ToArray()", source)
        self.assertIn("player.Stop()", source)
        self.assertIn("player.ClearQueue()", source)
        self.assertIn("player.ClearCaches()", source)
        self.assertIn("TeardownBoneAttachmentsObserved += attachments.Length", source)
        self.assertIn('attachment.BoneName = ""', source)
        self.assertIn("attachment.BoneIdx = -1", source)
        self.assertIn("attachment.UseExternalSkeleton = false", source)
        self.assertIn("attachment.ExternalSkeleton = new NodePath()", source)
        self.assertIn("attachmentParent.RemoveChild(attachment)", source)
        self.assertIn("attachment.Free()", source)
        self.assertIn("animationParent.RemoveChild(player)", source)
        self.assertIn("player.Free()", source)
        self.assertIn("foreach (Node node in importedNodes.Reverse())", source)
        self.assertIn("parent.RemoveChild(node)", source)
        self.assertIn("node.Free()", source)
        self.assertIn("VerifyTeardownAfterSceneFrames()", read("godot/Scripts/Tests/TestRunner.cs"))
        self.assertIn("TeardownImportedNodesFreed++", source)
        self.assertIn("TeardownImportedNodesStillValidAfterFree++", source)
        self.assertIn("TeardownBoneAttachmentsUnbound++", source)
        self.assertIn("TeardownBoneAttachmentsStillValidAfterFree++", source)
        self.assertIn("_clips.Clear()", source)
        self.assertIn("public override void _ExitTree()", source)
        self.assertIn("ReleaseForSceneTeardown();", source)
        self.assertIn("PendingImportedRoots.Add(importedRoot)", source)
        self.assertIn("PendingImportedNodes.AddRange(importedNodes)", source)
        self.assertIn("PendingAnimationPlayers.AddRange(animationPlayers)", source)
        self.assertIn("PendingBoneAttachments.AddRange(attachments)", source)
        self.assertIn("GodotObject.IsInstanceValid(node)", source)
        self.assertIn("QueueFreeTestFixture(populationHost);", read("godot/Scripts/Tests/TestRunner.cs"))
        self.assertIn("QueueFreeTestFixture(host);", read("godot/Scripts/Tests/TestRunner.cs"))
        self.assertIn("_actorVisual?.ReleaseForSceneTeardown()", read("godot/Scripts/World/NpcDialogueController.cs"))
        self.assertIn("_portraitVisual?.ReleaseForSceneTeardown()", read("godot/Scripts/World/NpcDialogueController.cs"))

    def test_gameplay_start_releases_player_packed_scene_wrapper_after_spawn(self):
        gameplay = read("godot/Scripts/GameplayController.cs")
        self.assertIn('PackedScene? packedPlayer = GD.Load<PackedScene>("res://scenes/actors/player.tscn")', gameplay)
        self.assertIn("player = packedPlayer.Instantiate<PlayerCharacter>()", gameplay)
        self.assertIn("packedPlayer.Dispose()", gameplay)
        self.assertLess(gameplay.index("player = packedPlayer.Instantiate<PlayerCharacter>()"),
            gameplay.index("packedPlayer.Dispose()"))
        self.assertIn("AddChild(player)", gameplay)

    def test_hero_animation_driver_clears_tree_and_player_target_caches_on_exit(self):
        source = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
        self.assertIn("_animationTree.ClearCaches()", source)
        self.assertIn("_animationPlayer.ClearCaches()", source)
        self.assertIn("_animationPlayer.ClearQueue()", source)

    def test_test_runner_releases_editor_pbr_texture_factory_cache_after_scene_cleanup(self):
        factory = read("godot/addons/eotr_art_pipeline/EotrProceduralPbrTextureFactory.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("public static int ClearCachedTextureSets()", factory)
        self.assertIn("Cache.Clear()", factory)
        self.assertIn("EotrProceduralPbrTextureFactory.ClearCachedTextureSets()", runner)
        self.assertIn("PrepareActorVisualsForFixtureTeardown(tree.Root)", runner)
        self.assertIn("actorVisualsReleasedBeforeDeletion={_actorVisualsReleasedBeforeFixtureDeletion}", runner)
        self.assertIn("private static int PrepareActorVisualsForFixtureTeardown(Node root)", runner)
        self.assertIn("private static int QueueFreeTestFixture(Node root)", runner)
        self.assertIn("private static int FreeTestFixture(Node root)", runner)
        self.assertIn("QueueFreeTestFixture(fixture);", runner)
        self.assertIn("PrepareActorVisualsForFixtureTeardown(tree.Root)", runner)
        self.assertIn("actorVisualsReleasedAtShutdown={actorVisualsReleasedAtShutdown}", runner)
        self.assertIn("actorRootFreeAttempts={Actors.OriginalActorVisual.TeardownRootFreeAttempts}", runner)
        self.assertIn("actorRootsStillValidAfterFree={Actors.OriginalActorVisual.TeardownRootsStillValidAfterFree}", runner)
        self.assertIn("actorPlayersStillValidAfterFree={Actors.OriginalActorVisual.TeardownAnimationPlayersStillValidAfterFree}", runner)
        self.assertIn("all_imported_bone_attachments_unbind_before_their_skeleton_leaves_the_scene_tree", runner)
        self.assertIn("imported_actor_subtrees_and_animation_players_are_destroyed_on_teardown", runner)
        self.assertIn("boneAttachmentsUnbound={Actors.OriginalActorVisual.TeardownBoneAttachmentsUnbound}", runner)
        self.assertIn("boneAttachmentsStillValidAfterFree={Actors.OriginalActorVisual.TeardownBoneAttachmentsStillValidAfterFree}", runner)
        self.assertIn("TeardownBoneAttachmentsStillValidAfterFree == 0", runner)
        self.assertIn("TeardownImportedNodesStillValidAfterFree == 0", runner)
        self.assertIn("importedNodesStillValidAfterFree={Actors.OriginalActorVisual.TeardownImportedNodesStillValidAfterFree}", runner)
        self.assertIn("_actorVisualsReleasedBeforeFixtureDeletion++", runner)
        cleanup_helpers = runner[:runner.index("private static int PrepareActorVisualsForFixtureTeardown(Node root)")]
        self.assertNotRegex(cleanup_helpers, r"\b[A-Za-z_][A-Za-z0-9_.]*\.(?:QueueFree|Free)\(\);")
        self.assertIn("FindDescendants<Actors.OriginalActorVisual>(root).ToArray()", runner)
        self.assertIn("visual.ReleaseForSceneTeardown();", runner)
        self.assertIn("actorVisualsReleasedAtShutdown={actorVisualsReleasedAtShutdown}", runner)
        self.assertIn("pbrTextureSetsReleased={releasedPbrSets}", runner)

    def test_shutdown_cleanup_timer_runs_even_when_test_tree_is_paused(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("bool wasPausedBeforeShutdown = shutdownTree.Paused", runner)
        self.assertIn("shutdownTree.Paused = false", runner)
        self.assertIn("shutdownTree.CreateTimer(.12, true).Timeout += FinishTestRunnerAfterCleanup", runner)
        self.assertIn("tree.Paused = false;", runner)
        self.assertIn('[EOTR][TEST_CLEANUP] shutdown callback started.', runner)

    def test_runtime_pool_releases_retained_nodes_and_packed_scenes(self):
        pool = read("godot/Scripts/Systems/RuntimeObjectPool.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("public bool ForgetPoolKey(string poolKey)", pool)
        self.assertIn("scene.Dispose()", pool)
        self.assertIn("public int ClearForShutdown()", pool)
        self.assertIn("_available.Clear()", pool)
        self.assertIn("_scenes.Clear()", pool)
        self.assertIn("_snapshots.Clear()", pool)
        self.assertIn("ClearForShutdown();", pool)
        self.assertIn('const string poolKey = "tests/old-lease-safe"', runner)
        self.assertIn('const string poolKey = "tests/pool-lease"', runner)
        self.assertEqual(runner.count("pool.ForgetPoolKey(poolKey)"), 2)
        self.assertIn("runtimePool?.ClearForShutdown()", runner)
        self.assertIn("pooledInstancesReleased={pooledInstancesReleased}", runner)

    def test_audio_manager_stops_detaches_and_disposes_generator_playback_resources(self):
        audio = read("godot/Scripts/Systems/AudioManager.cs")
        exit_start = audio.index("public override void _ExitTree()")
        shutdown = audio[exit_start:]
        self.assertIn("static void StopAndDetach(AudioStreamPlayer? player)", shutdown)
        self.assertIn("player.Stop()", shutdown)
        self.assertIn("player.Stream = null!", shutdown)
        self.assertIn("static void ReleaseResource(GodotObject? resource)", shutdown)
        self.assertIn("resource.Dispose()", shutdown)
        for name in ("music", "ambience", "sfx", "dialogue"):
            self.assertIn(f"ReleaseResource(_{name}Playback)", shutdown)
            self.assertIn(f"ReleaseResource(_{name}Generator)", shutdown)
        self.assertIn("foreach (AudioStreamWav stream in _spatialCueStreams.Values)", shutdown)
        self.assertIn("ReleaseResource(stream)", shutdown)
        self.assertLess(shutdown.index("player.Stream = null!"), shutdown.index("ReleaseResource(_musicPlayback)"))
        self.assertLess(shutdown.index("ReleaseResource(_musicPlayback)"), shutdown.index("_musicPlayback = null"))

    def test_test_runner_releases_impact_and_procedural_pbr_resource_caches(self):
        impacts = read("godot/Scripts/Systems/CombatImpactFeedback.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("public static int ClearResourceCache()", impacts)
        self.assertIn("ResourceCache.Clear()", impacts)
        self.assertIn("CombatImpactFeedback.ClearResourceCache()", runner)
        self.assertIn("impactResourceSetsReleased={impactResourceSetsReleased}", runner)
        self.assertIn("EotrProceduralPbrTextureFactory.ClearCachedTextureSets()", runner)

    def test_region_and_environment_streamers_release_threaded_packed_scenes(self):
        region_loader = read("godot/Scripts/World/WorldRegionLoader.cs")
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        chunk_streamer = read("godot/Scripts/World/RegionalEnvironmentChunkStreamer.cs")
        self.assertIn("instance = packed.Instantiate()", region_loader)
        self.assertIn("packed.Dispose()", region_loader)
        self.assertEqual(world_builder.count("packed.Dispose()"), 3)
        self.assertEqual(world_builder.count("instance = packed.Instantiate()"), 3)
        self.assertIn("packed.Dispose()", chunk_streamer)
        self.assertIn("instance = packed.Instantiate()", chunk_streamer)
        stale_start = chunk_streamer.index("if (!_wasCommitted ||")
        stale_end = chunk_streamer.index("Node? instance = null", stale_start)
        stale_branch = chunk_streamer[stale_start:stale_end]
        self.assertIn("packed.Dispose()", stale_branch)
        self.assertIn("continue;", stale_branch)

    def test_region_population_disposes_enemy_and_boss_controller_templates(self):
        composer = read("godot/Scripts/World/RegionPopulationComposer.cs")
        self.assertIn("PackedScene? enemyTemplate = ResourceLoader.Load<PackedScene>", composer)
        self.assertIn("PackedScene? bossTemplate = ResourceLoader.Load<PackedScene>", composer)
        self.assertIn("enemyTemplate?.Dispose()", composer)
        self.assertIn("bossTemplate?.Dispose()", composer)
        self.assertIn("finally", composer)
        self.assertIn("enemyTemplate.Dispose()", composer)
        self.assertIn("bossTemplate.Dispose()", composer)
        self.assertLess(composer.index("try\n        {\n        var created"), composer.index("finally\n        {\n            // These controller scenes"))

    def test_test_runner_releases_all_temporary_packed_scene_wrappers(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        helper_start = runner.index("private static Node InstantiateAndRelease(PackedScene packed)")
        helpers_end = runner.index("private static IEnumerable<T> FindDescendants<T>", helper_start)
        helpers = runner[helper_start:helpers_end]
        test_methods = runner[:helper_start]
        self.assertIn("packed.Dispose()", helpers)
        self.assertIn("return packed.Instantiate()", helpers)
        self.assertIn("return packed.Instantiate<T>()", helpers)
        self.assertIn("return packed.GetState()", helpers)
        self.assertIn("HasPackedSceneAsset", test_methods)
        self.assertIn("InstantiateAndRelease(packed)", test_methods)
        self.assertIn("GetSceneStateAndRelease(packed)", test_methods)
        self.assertIn("GetSceneStateAndInstantiateAndRelease(packed)", test_methods)
        self.assertNotIn("packed.Instantiate()", test_methods)
        self.assertNotIn("packed.Instantiate<", test_methods)
        self.assertNotIn("packed.GetState()", test_methods)
        self.assertIn("state = packed.GetState()", helpers)
        self.assertIn("Node instance = packed.Instantiate()", helpers)
        self.assertIn("return (state, instance)", helpers)
        self.assertIn("packed.Dispose()", helpers)

    def test_enemy_boss_and_merchant_hosts_release_owned_original_visuals_on_exit(self):
        enemy = read("godot/Scripts/Actors/EnemyCharacter.cs")
        boss = read("godot/Scripts/Actors/BossCharacter.cs")
        merchant = read("godot/Scripts/World/ShopkeeperInteractable.cs")
        for source in (enemy, merchant):
            self.assertIn("public override void _ExitTree()", source)
            self.assertIn("ReleaseForSceneTeardown()", source)
            self.assertIn(".Stop()", source)
        self.assertIn("base._ExitTree()", boss)


if __name__ == "__main__":
    unittest.main()
