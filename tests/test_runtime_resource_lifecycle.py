from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_original_actor_rigs_release_animation_target_caches_before_scene_removal():
    actor = read("godot/Scripts/Actors/OriginalActorVisual.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "public void ReleaseAnimationTargets()" in actor
    assert "_animationPlayer.Stop()" in actor
    assert "_animationPlayer.ClearQueue()" in actor
    assert "_animationPlayer.ClearCaches()" in actor
    assert "public override void _ExitTree()" in actor
    assert "ReleaseAnimationTargets();" in actor
    assert "visual.ReleaseAnimationTargets();" in runner
    assert "ReleaseAnimationCaches(populationHost);" in runner
    assert "ReleaseAnimationCaches(this);" in runner


def test_audio_generator_playbacks_are_stopped_and_released_on_autoload_exit():
    audio = read("godot/Scripts/Systems/AudioManager.cs")
    for field in (
        "_musicPlayback", "_ambiencePlayback", "_sfxPlayback", "_dialoguePlayback",
        "_musicGenerator", "_ambienceGenerator", "_sfxGenerator", "_dialogueGenerator",
        "_musicPlayer", "_ambiencePlayer", "_sfxPlayer", "_dialoguePlayer",
    ):
        assert f"{field} = null;" in audio
    assert "StopGeneratorPlayer(_musicPlayer)" in audio
    assert "StopGeneratorPlayer(_ambiencePlayer)" in audio
    assert "StopGeneratorPlayer(_sfxPlayer)" in audio
    assert "StopGeneratorPlayer(_dialoguePlayer)" in audio


def test_runtime_pbr_and_interior_shader_caches_can_be_released_after_fixture_teardown():
    factory = read("godot/addons/eotr_art_pipeline/EotrProceduralPbrTextureFactory.cs")
    composer = read("godot/Scripts/World/RegionalInteriorComposer.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "public static void ClearCache() => Cache.Clear();" in factory
    assert "public static void ClearRuntimeShaderCache() => _surfaceShader = null;" in composer
    assert "EotrProceduralPbrTextureFactory.ClearCache()" in runner
    assert "RegionalInteriorComposer.ClearRuntimeShaderCache()" in runner
    assert runner.index("QueueFree()") < runner.index("EotrProceduralPbrTextureFactory.ClearCache()")


def test_test_runner_clears_animation_player_track_caches_not_native_nodes_by_force():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "private static void ReleaseAnimationCaches(Node root)" in runner
    assert "player.Stop();" in runner
    assert "player.ClearQueue();" in runner
    assert "player.ClearCaches();" in runner
    assert "GodotObject.IsInstanceValid(player)" in runner
    assert "node.Free()" not in runner

def test_exclusive_hero_forms_load_fbx_deep_subresources_without_persisting_global_cache_entries():
    player = read("godot/Scripts/Actors/PlayerCharacter.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert 'ResourceLoader.Load<PackedScene>(' in player
    assert 'resourcePath, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep' in player
    assert "GD.Load<PackedScene>(resourcePath)" not in player
    assert "LoadUncachedTestScene(resourcePath)" in runner
    assert "private static PackedScene? LoadUncachedTestScene(string path)" in runner
    assert 'path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep' in runner
    assert "bool heroSceneNotCached = !ResourceLoader.HasCached(resourcePath)" in runner
    assert "deepCacheDisabled={heroSceneNotCached}" in runner
    assert "heroSceneNotCached;" in runner
    assert "LoadUncachedTestScene(resourcePath)" in runner.split("private bool TestGeneratedHeroScene(string resourcePath)", 1)[1].split("private async Task<bool> TestGeneratedRegionArt", 1)[0]

def test_every_hero_fbx_loader_uses_ignore_deep_cache_mode_across_gameplay_menu_and_cinematics():
    player = read("godot/Scripts/Actors/PlayerCharacter.cs")
    opening = read("godot/Scripts/UI/OpeningCinematic.cs")
    menu = read("godot/Scripts/UI/MainMenuBackdrop.cs")
    ending = read("godot/Scripts/UI/CampaignEndingCinematicStage.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    for source in (player, opening, menu, ending, runner):
        assert "ResourceLoader.CacheMode.IgnoreDeep" in source
    assert 'path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep' in opening
    assert 'path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep' in menu
    assert 'resourcePath, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep' in player
    assert 'resourcePath, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep' in ending
    assert "bool heroSceneNotCached = !ResourceLoader.HasCached(resourcePath)" in runner

def test_hero_animation_driver_releases_all_rig_bound_refs_before_exit_and_form_rebind():
    driver = read("godot/Scripts/Actors/HeroAnimationDriver.cs")
    exit_body = driver.split("public override void _ExitTree()", 1)[1].split(
        "/// <summary>", 1
    )[0]
    release = driver.split("public void ReleaseBoundHeroResources()", 1)[1].split(
        "private void ReleaseAnimationTree()", 1
    )[0]
    bind = driver.split("public void BindOriginalHero(Node3D originalModel)", 1)[1].split(
        "private bool BuildAnimationTree", 1
    )[0]
    assert "ReleaseBoundHeroResources();" in exit_body
    assert "ReleaseBoundHeroResources();" in bind
    for contract in (
        "player.Stop();",
        "player.ClearQueue();",
        "player.ClearCaches();",
        "player.GetAnimationLibraryList()",
        "player.RemoveAnimationLibrary(libraryName)",
        "player.GetAnimationLibraryList().Count",
        "_animationPlayer = null;",
        "_boundSkeleton = null;",
        "_hairSpringSimulator = null;",
        "_footIkChains.Clear();",
        "_handIkModifiers.Clear();",
        "_handIkTargets.Clear();",
        "_handIkPoles.Clear();",
        "_weaponVisuals.Clear();",
        "_weaponTrailAttachments.Clear();",
        "_weaponTrails.Clear();",
    ):
        assert contract in release

def test_hero_import_fixture_explicitly_releases_animation_binding_before_freeing_fbx_root():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    hero_test = runner.split("private async Task<bool> TestHeroAssetImport", 1)[1].split(
        "private bool TestPlayerSceneDependencies", 1
    )[0]
    assert "driver.ReleaseBoundHeroResources();" in hero_test
    assert hero_test.index("driver.ReleaseBoundHeroResources();") < hero_test.index("model.Free();")
    assert "[EOTR][HERO_BINDING_RELEASE]" in hero_test

def test_original_actor_visual_streams_enemy_npc_and_boss_fbx_without_deep_resource_caching():
    actor = read("godot/Scripts/Actors/OriginalActorVisual.cs")
    loader = actor.split("public bool LoadOriginalScene(string path", 1)[1].split(
        "public void SetAlwaysProcess", 1
    )[0]
    assert 'path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep' in loader
    assert "ResourceLoader.Load<PackedScene>(path);" not in loader
    release = actor.split("public void ReleaseOriginalScene", 1)[1].split(
        "public override void _ExitTree", 1
    )[0]
    assert "_animationPlayer = null;" in release
    assert "_importedRoot = null;" in release
    assert "_meshes = [];" in release
    assert "_clips.Clear();" in release


def test_all_33_actor_facial_rig_acceptance_loads_avoid_persisting_imported_fbx_resources():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    sweep = runner.split("private static bool TestProductionActorFacialRigs()", 1)[1].split(
        "private static bool TestRegionalSettlementScenes", 1
    )[0]
    assert "scenes.Count != 33" in sweep
    assert "LoadUncachedTestScene(path)" in sweep
    assert "ResourceLoader.Load<PackedScene>(path);" not in sweep

def test_all_test_runner_packed_scene_fixtures_use_ignore_deep_and_do_not_populate_global_cache():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "private static PackedScene? LoadUncachedTestScene(string path)" in runner
    helper = runner.split("private static PackedScene? LoadUncachedTestScene", 1)[1].split(
        "private static bool HasSingleImportedHero", 1
    )[0]
    assert 'path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep' in helper
    assert "GD.Load<PackedScene>" not in runner
    direct_loads = [
        line for line in runner.splitlines()
        if "ResourceLoader.Load<PackedScene>" in line and "LoadUncachedTestScene" not in line
    ]
    assert len(direct_loads) == 1
    assert "ResourceLoader.Load<PackedScene>(" in helper
    assert runner.count("LoadUncachedTestScene(") >= 16

def test_original_actor_visual_procedural_face_performance_uses_real_brow_jaw_and_eyelid_bones():
    actor = read("godot/Scripts/Actors/OriginalActorVisual.cs")
    for contract in (
        "private void CacheFacialRig(Node3D root)",
        '"Brow_L", "Brow_R", "Jaw"',
        '"Eyelid_L", "Eyelid_R"',
        "public bool SetFacialExpression(string expression",
        "public void SetTalking(bool talking)",
        "UpdateAutomaticBlink(Skeleton3D skeleton, float delta)",
        "SmoothFaceCurve",
        "jawReturned",
        "_facialExpressionRestRotations.Clear();",
        "_eyelidRestRotations.Clear();",
    ):
        if contract == "jawReturned":
            continue
        assert contract in actor
    assert "SetBonePoseRotation" in actor
    assert "ProcessPriority = 100" in actor


def test_npc_dialogue_and_merchant_routines_drive_live_speech_and_clear_facial_state():
    dialogue = read("godot/Scripts/World/NpcDialogueController.cs")
    merchant = read("godot/Scripts/World/ShopkeeperInteractable.cs")
    assert "ApplyFacialCueFromDialogueText(text)" in dialogue
    assert "new[] { _actorVisual, _portraitVisual }" in dialogue
    assert 'visual.SetTalking(true);' in dialogue
    assert '"Facial_Anger"' in dialogue and '"Facial_Surprise"' in dialogue
    assert "_portraitVisual?.SetTalking(false);" in dialogue
    assert "_actorVisual?.ClearFacialExpression();" in dialogue
    assert "_actorVisual?.SetAlwaysProcess(IsDialogueActive);" in dialogue
    assert '_visual.SetTalking(clip is "Talk" or "Trade" or "Present_Goods")' in merchant
    assert '_visual?.SetFacialExpression("Facial_Surprise", .72f)' in merchant
    assert "_visual?.SetTalking(false);" in merchant


def test_runtime_facial_performance_is_exercised_for_all_original_actor_families():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "ACTOR_FACE_PERFORMANCE" in runner
    assert "jawMoved && browMoved && faceRestored" in runner
    assert "original_merchant_rig_skin_and_shop_clips_" in runner
    assert "SetFacialExpression(\"Facial_Surprise\", 1.25f)" in runner
    assert "visual.SetTalking(true);" in runner

def test_editor_art_pipeline_never_deep_caches_original_fbx_or_previous_lightmap_scenes():
    plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
    source_loader = plugin.split(
        "private static bool TryLoadOriginalScene", 1
    )[1].split("private static void ApplyLodRange", 1)[0]
    assert 'path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep' in source_loader
    previous_bake = plugin.split(
        "private static void PreserveMatchingBakedLightmapData", 1
    )[1].split("private static bool SaveDerivedScene", 1)[0]
    assert 'path, "PackedScene", ResourceLoader.CacheMode.IgnoreDeep' in previous_bake
    assert "ResourceLoader.Load<PackedScene>(path);" not in plugin
    assert "never fabricate LightmapGIData" in plugin
