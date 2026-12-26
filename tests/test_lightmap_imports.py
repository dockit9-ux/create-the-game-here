import importlib.util
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
MODULE_PATH = ROOT / "godot" / "tools" / "configure_lightmap_imports.py"
SPEC = importlib.util.spec_from_file_location("configure_lightmap_imports", MODULE_PATH)
assert SPEC is not None and SPEC.loader is not None
LIGHTMAP = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(LIGHTMAP)


class LightmapImportProfileTests(unittest.TestCase):
    def test_godot_canonical_float_spelling_is_accepted(self):
        with tempfile.TemporaryDirectory() as directory:
            sidecar = Path(directory) / "Environment.fbx.import"
            sidecar.write_text(
                "[remap]\nimporter=scene\n\n[params]\n"
                "meshes/light_baking=2\n"
                "meshes/lightmap_texel_size=0.4\n",
                encoding="utf-8",
            )
            self.assertFalse(
                LIGHTMAP.update_import_sidecar(sidecar, "0.40", check_only=True)
            )

    def test_lightmap_check_rejects_a_different_numeric_texel_size(self):
        with tempfile.TemporaryDirectory() as directory:
            sidecar = Path(directory) / "Environment.fbx.import"
            sidecar.write_text(
                "[params]\nmeshes/light_baking=2\n"
                "meshes/lightmap_texel_size=0.5\n",
                encoding="utf-8",
            )
            with self.assertRaisesRegex(ValueError, "expected numeric value"):
                LIGHTMAP.update_import_sidecar(sidecar, "0.40", check_only=True)

    def test_missing_static_lightmap_settings_are_added_without_losing_existing_values(self):
        with tempfile.TemporaryDirectory() as directory:
            sidecar = Path(directory) / "Building.fbx.import"
            sidecar.write_text(
                "[remap]\nimporter=scene\n\n[params]\n"
                "nodes/root_type=\"Node3D\"\n",
                encoding="utf-8",
            )
            changed = LIGHTMAP.update_import_sidecar(
                sidecar, LIGHTMAP.INTERIOR_TEXEL_SIZE, check_only=False
            )
            output = sidecar.read_text(encoding="utf-8")
            self.assertTrue(changed)
            self.assertIn("nodes/root_type=\"Node3D\"", output)
            self.assertIn("meshes/light_baking=2", output)
            self.assertIn("meshes/lightmap_texel_size=0.18", output)

    def test_scene_import_uses_static_lightmaps_not_static_only(self):
        importer = MODULE_PATH.read_text(encoding="utf-8")
        self.assertIn('STATIC_LIGHT_BAKING_VALUE = "2"', importer)
        self.assertNotIn('STATIC_LIGHT_BAKING_VALUE = "1"', importer)

        # Godot ResourceImporterScene enum order is Disabled=0, Static=1,
        # Static Lightmaps=2, Dynamic=3. Value 1 sets GI_MODE_STATIC but
        # does not generate UV2; value 2 is required for LightmapGI baking.
        with tempfile.TemporaryDirectory() as directory:
            sidecar = Path(directory) / "Environment.fbx.import"
            sidecar.write_text("[params]\nmeshes/light_baking=1\n", encoding="utf-8")
            changed = LIGHTMAP.update_import_sidecar(sidecar, "0.40", check_only=False)
            self.assertTrue(changed)
            self.assertIn("meshes/light_baking=2", sidecar.read_text(encoding="utf-8"))

    def test_hidden_terrain_collision_meshes_are_excluded_from_static_lightmaps(self):
        importer = (ROOT / "godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text(encoding="utf-8")
        art_pipeline = (ROOT / "godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text(encoding="utf-8")
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")

        self.assertIn('mesh.SetMeta("eotr_collision_only", true)', importer)
        self.assertIn('mesh.Set("gi_mode", 0)', importer)
        self.assertIn("mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off", importer)
        self.assertIn("mesh.HasMeta(\"eotr_collision_only\")", runner)
        self.assertIn('"TerrainCollision", StringComparison.OrdinalIgnoreCase', runner)
        self.assertIn("ConfigureCollisionOnlyMeshes(root)", art_pipeline)
        self.assertIn("RemoveEmbeddedTerrainCollisionMeshes(lod)", art_pipeline)
        self.assertIn("RemoveEmbeddedTerrainCollisionMeshes(chunk)", art_pipeline)
        self.assertIn("parent.RemoveChild(duplicate)", art_pipeline)
        self.assertIn("duplicate.Free()", art_pipeline)
        self.assertGreaterEqual(art_pipeline.count("RemoveEmbeddedTerrainCollisionMeshes(lod)"), 2)
        self.assertIn('mesh.Set("gi_mode", 0)', art_pipeline)
        collision_configuration = art_pipeline.index("ConfigureCollisionOnlyMeshes(root)")
        scene_pack = art_pipeline.index("packed.Pack(root)", collision_configuration)
        self.assertLess(collision_configuration, scene_pack)
        self.assertIn("hiddenEmbeddedCollisionSourceCount++", runner)
        self.assertIn("if (hasCollisionMetadata)", runner)
        self.assertIn("taggedCollisionMeshCount > 0", runner)
        self.assertIn("collisionLightBakeErrors == 0", runner)
        self.assertIn("visibleCollisionMeshErrors == 0", runner)

    def test_streamed_art_chunks_require_uv2_but_not_collision_nodes(self):
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        helper_start = runner.index("private bool TestStaticLightmapReadiness(")
        helper_end = runner.index("private bool TestStaticModelImport(", helper_start)
        helper = runner[helper_start:helper_end]

        self.assertIn("bool requireCollision = false", helper)
        self.assertIn("bool collisionContractReady = !requireCollision", helper)
        self.assertIn("collisionContractReady", helper)

        resident_start = runner.index("bool[] residentRegionLightmapResults")
        resident_end = runner.index("string[] expandedRegionIds", resident_start)
        resident_calls = runner[resident_start:resident_end]
        self.assertEqual(resident_calls.count("requireCollision: true"), 5)

        chunks_start = resident_end
        chunks_end = runner.index("all_sixty_four_streamed_lod0_region_chunks_have_uv2_and_static_gi_meshes", chunks_start)
        chunks = runner[chunks_start:chunks_end]
        self.assertIn("TestStaticLightmapReadiness(chunkPath)", chunks)
        self.assertNotIn("requireCollision: true", chunks)


    def test_every_region_and_streamed_lod0_chunk_has_a_self_contained_lightmap_node(self):
        pipeline = (ROOT / "godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text(encoding="utf-8")
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")

        self.assertIn("private static LightmapGI AddSettlementLightmapGi(Node3D root)", pipeline)
        self.assertIn('Name = "SettlementLightmapGI"', pipeline)
        self.assertIn("Directional = true", pipeline)
        self.assertIn("AddSettlementLightmapGi(root);", pipeline)
        self.assertIn("AddSettlementLightmapGi(chunk);", pipeline)
        self.assertIn("AddSettlementLightmapGi(root)", pipeline)
        self.assertIn("No LightmapGIData placeholder is attached here", pipeline)
        self.assertIn("FindDescendants<LightmapGI>(root).ToArray()", runner)
        self.assertIn('lightmapNodes[0].Name == "SettlementLightmapGI"', runner)
        self.assertIn("lightmapNodeReady && collisionContractReady", runner)

    def test_editor_bake_uses_godot_lightmap_plugin_and_requires_real_saved_data(self):
        pipeline = (ROOT / "godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text(encoding="utf-8")
        self.assertIn('"LightmapGIEditorPlugin"', pipeline)
        self.assertIn('lightmapEditorPlugin.Call("_bake")', pipeline)
        self.assertIn("outputData.TakeOverPath(lightmapDataPath)", pipeline)
        self.assertIn("bakedData.GetUserCount() <= 0", pipeline)
        self.assertIn("bakedData.LightmapTextures.Count <= 0", pipeline)
        self.assertIn("FileExists(lightmapDataPath)", pipeline)
        self.assertIn("GetAllLightmapBakeTargets()", pipeline)
        self.assertIn("streamed_lod0_chunks=64", pipeline)
        self.assertIn("all=baked-preserved; no_placeholder_data=true", pipeline)

    def test_art_source_packedscenes_are_released_after_each_instantiate(self):
        pipeline = (ROOT / "godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text(encoding="utf-8")
        self.assertEqual(pipeline.count("source.Dispose();"), 5)
        self.assertEqual(pipeline.count("collisionSource.Dispose();"), 2)
        self.assertNotIn("previousPacked?.Dispose()", pipeline)
        self.assertIn("packed.Dispose()", pipeline)
        self.assertIn("ResourceLoader.Load<LightmapGIData>(lightmapDataPath)", pipeline)
        self.assertIn("GetLightmapFingerprintSidecarPath(scenePath)", pipeline)
        self.assertIn("WriteLightmapFingerprintSidecar(scenePath, bakedFingerprint)", pipeline)
        self.assertIn("TryReadLightmapFingerprintSidecar(", pipeline)
        self.assertIn("savedFingerprint == expectedFingerprint", pipeline)
        prepare_start = pipeline.index("private static void PrepareLightmapBakeStatus(")
        prepare_end = pipeline.index("private static string ComputeLightmapBakeFingerprint(", prepare_start)
        prepare = pipeline[prepare_start:prepare_end]
        self.assertNotIn(".Instantiate()", prepare)

    def test_failed_import_collision_shape_frees_both_unparented_nodes(self):
        post_import = (ROOT / "godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs").read_text(encoding="utf-8")
        marker = "if (shape.Shape is null)"
        start = post_import.index(marker)
        end = post_import.index("continue;", start)
        failure_branch = post_import[start:end]
        self.assertIn("shape.Free();", failure_branch)
        self.assertIn("body.Free();", failure_branch)
        self.assertLess(failure_branch.index("shape.Free();"), failure_branch.index("body.Free();"))

    def test_derived_scene_packing_disposes_temporary_packedscene_wrapper(self):
        pipeline = (ROOT / "godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text(encoding="utf-8")
        start = pipeline.index("private static bool SaveDerivedScene(Node3D root, string path)")
        end = pipeline.index("private static void SetOwnerRecursively", start)
        helper = pipeline[start:end]
        self.assertIn("var packed = new PackedScene()", helper)
        self.assertIn("Error packError = packed.Pack(root)", helper)
        self.assertIn("Error saveError = ResourceSaver.Save(packed, path)", helper)
        self.assertIn("finally", helper)
        self.assertIn("packed.Dispose()", helper)

    def test_lightmap_status_fingerprint_preserves_only_matching_bakes(self):
        pipeline = (ROOT / "godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text(encoding="utf-8")
        self.assertIn("PrepareLightmapBakeStatus(root, path)", pipeline)
        self.assertIn("ComputeLightmapBakeFingerprint(root)", pipeline)
        self.assertIn("SHA256.HashData", pipeline)
        self.assertIn('"eotr_lightmap_fingerprint"', pipeline)
        self.assertIn('"eotr_lightmap_status", "baked-preserved"', pipeline)
        self.assertIn('"bake-invalidated"', pipeline)
        self.assertIn("current.LightData = previousData", pipeline)
        self.assertIn("previousData.GetUserCount() > 0", pipeline)

    def test_vulkan_bake_workflow_uses_real_editor_and_reopen_acceptance(self):
        workflow_path = ROOT / ".github/workflows/godot-lightmap-bake.yml"
        workflow = workflow_path.read_text(encoding="utf-8")
        self.assertIn("mesa-vulkan-drivers", workflow)
        self.assertIn("xvfb-run", workflow)
        self.assertIn("--rendering-method mobile --rendering-driver vulkan", workflow)
        self.assertIn("EOTR_BAKE_LIGHTMAPS=1", workflow)
        self.assertIn("EOTR_REQUIRE_BAKED_LIGHTMAPS=1", workflow)
        self.assertIn('test "$VERIFIED" -eq 69', workflow)
        self.assertIn("git add godot/scenes/generated/regions", workflow)
        self.assertIn("without an apk export", workflow.lower())

    def test_lightmap_bake_scene_switch_retries_are_throttled_and_bounded(self):
        plugin = (ROOT / "godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text(encoding="utf-8")
        start = plugin.index("private async Task<Node> OpenAndSelectBakeScene(")
        end = plugin.index("private async void BakeAllFiveRegionLightmaps()", start)
        helper = plugin[start:end]
        self.assertIn("const int retryIntervalFrames = 120", helper)
        self.assertIn("const int maximumOpenAttempts = 5", helper)
        self.assertIn("frame >= nextOpenAttemptFrame && openAttempts < maximumOpenAttempts", helper)
        self.assertIn("nextOpenAttemptFrame = frame + retryIntervalFrames", helper)
        self.assertIn("editor.OpenSceneFromPath(scenePath)", helper)
        self.assertNotIn("frame % 12 == 0", helper)
        self.assertIn("for (int frame = 0; frame < 3600; frame++)", helper)

    def test_runtime_pbr_maps_retain_astc_or_etc2_without_rgba_expansion_and_dispose_images(self):
        factory = (ROOT / "godot/addons/eotr_art_pipeline/EotrProceduralPbrTextureFactory.cs").read_text(encoding="utf-8")
        self.assertIn("private static Texture2D CreateRuntimeTexture(", factory)
        self.assertIn("new PortableCompressedTexture2D { KeepCompressedBuffer = true }", factory)
        self.assertIn("PortableCompressedTexture2D.CompressionMode.Astc", factory)
        self.assertIn("PortableCompressedTexture2D.CompressionMode.Etc2", factory)
        self.assertIn("texture.GetCompressionMode()", factory)
        self.assertIn("ImageTexture.CreateFromImage(image)", factory)
        self.assertIn("albedoImage.Dispose()", factory)
        self.assertIn("normalImage.Dispose()", factory)
        self.assertIn("ormImage.Dispose()", factory)
        self.assertIn("ASTC/ETC2", factory)
        self.assertNotIn("DecompressForImageTexture", factory)


    def test_three_campaign_decision_routes_are_played_and_save_roundtripped(self):
        runner = (ROOT / "godot/Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8")
        helper_start = runner.index("private bool TestCampaignDecisionRoundtrip()")
        helper_end = runner.index("private bool TestStaticLightmapReadiness(", helper_start)
        helper = runner[helper_start:helper_end]
        self.assertIn('("restoration", index => NarrativeChoiceCatalog.Choices[index].First.Id)', helper)
        self.assertIn('("balance", index => index < 3', helper)
        self.assertIn('("containment", index => NarrativeChoiceCatalog.Choices[index].Second.Id)', helper)
        self.assertIn("TryRecordStoryChoice", helper)
        self.assertIn("HasAllCompletedCampaignDecisions", helper)
        self.assertIn("CampaignConsequenceCatalog.Resolve", helper)
        self.assertIn("QuestService.Instance.Restore(persistedQuests)", helper)
        self.assertIn("WorldService.Instance.Restore(persistedWorld)", helper)
        self.assertIn("CampaignEndingUnlocked", helper)

    def test_live_gameplay_launches_final_3d_epilogue_after_dialogue_closes(self):
        gameplay = (ROOT / "godot/Scripts/GameplayController.cs").read_text(encoding="utf-8")
        dialogue = (ROOT / "godot/Scripts/World/NpcDialogueController.cs").read_text(encoding="utf-8")
        self.assertIn("CampaignEndingUnlocked += OnCampaignEndingUnlocked", gameplay)
        self.assertIn("CampaignEndingUnlocked -= OnCampaignEndingUnlocked", gameplay)
        self.assertIn("NpcDialogueController.HasActiveDialogue", gameplay)
        self.assertIn("tree.CreateTimer(.1, true)", gameplay)
        self.assertIn("stage.Configure(outcome.Route, heroForm)", gameplay)
        self.assertIn("stage.CloseRequested += OnCampaignEndingCloseRequested", gameplay)
        self.assertIn('SetPersistentFlag("campaign.ending.presented")', gameplay)
        self.assertIn("GetTree().Paused = false", gameplay)
        self.assertIn("public static bool HasActiveDialogue", dialogue)
        self.assertIn("ActiveSession.IsDialogueActive", dialogue)

    def test_final_epilogue_has_bilingual_choice_recap_and_world_return_action(self):
        stage = (ROOT / "godot/Scripts/UI/CampaignEndingCinematicStage.cs").read_text(encoding="utf-8")
        self.assertIn("BuildEpilogueOverlay()", stage)
        self.assertIn("GetEndingTitle(Route, english)", stage)
        self.assertIn("GetEndingBody(Route, english)", stage)
        self.assertIn("GetDecisionRecapLines", stage)
        self.assertIn('Name = "EpilogueDecisionRecap"', stage)
        self.assertIn('Name = "EpilogueReturnButton"', stage)
        self.assertIn('"Return to the world"', stage)
        self.assertIn('"العودة إلى العالم"', stage)
        self.assertIn("CloseRequested?.Invoke()", stage)

    def test_static_environment_filter_excludes_characters_and_collision_only_meshes(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            environment = root / "art" / "regions" / "forest" / "EOTR_Environment_LOD0.fbx"
            interior = root / "art" / "regions" / "forest" / "EOTR_House_Interior.fbx"
            collision = root / "art" / "regions" / "forest" / "EOTR_TerrainCollision.fbx"
            actor = root / "art" / "actors" / "EOTR_Enemy.fbx"
            character = root / "art" / "characters" / "EOTR_Hero.fbx"
            for path in (environment, interior, collision, actor, character):
                path.parent.mkdir(parents=True, exist_ok=True)
                path.touch()

            self.assertTrue(LIGHTMAP.is_static_environment_asset(environment, root))
            self.assertTrue(LIGHTMAP.is_static_environment_asset(interior, root))
            self.assertFalse(LIGHTMAP.is_static_environment_asset(collision, root))
            self.assertFalse(LIGHTMAP.is_static_environment_asset(actor, root))
            self.assertFalse(LIGHTMAP.is_static_environment_asset(character, root))
            self.assertEqual(LIGHTMAP.texel_size_for(interior), "0.18")
            self.assertEqual(LIGHTMAP.texel_size_for(environment), "0.40")


if __name__ == "__main__":
    unittest.main()
