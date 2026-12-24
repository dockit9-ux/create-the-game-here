import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionalEnvironmentChunkStreamingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.streamer = read("godot/Scripts/World/RegionalEnvironmentChunkStreamer.cs")
        cls.canopy = read("godot/Scripts/World/RegionalCanopyStreamer.cs")
        cls.wildlife = read("godot/Scripts/World/RegionalWildlifeStreamer.cs")
        cls.wildlife_shader = read("godot/shaders/eotr_ambient_bird.gdshader")
        cls.builder = read("godot/Scripts/World/WorldBuilder.cs")
        cls.catalog = read("godot/Scripts/World/RegionSceneCatalog.cs")
        cls.plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        cls.post_import = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        cls.generator = read("Tools/Blender/generate_aaa_region_expansions.py")

    def test_runtime_canopy_binds_cached_biome_pbr_albedo_normal_and_orm_maps(self):
        self.assertIn('EotrProceduralPbrTextureFactory.Get(_regionId, "bark")', self.canopy)
        self.assertIn('EotrProceduralPbrTextureFactory.Get(_regionId, "foliage")', self.canopy)
        self.assertIn('SetShaderParameter("albedo_texture", textures.Albedo)', self.canopy)
        self.assertIn('SetShaderParameter("normal_texture", textures.Normal)', self.canopy)
        self.assertIn('SetShaderParameter("orm_texture", textures.Orm)', self.canopy)
        self.assertIn('SetShaderParameter("use_albedo_texture", true)', self.canopy)
        self.assertIn('SetShaderParameter("use_orm_texture", true)', self.canopy)
        self.assertIn('SetShaderParameter("use_normal_texture", true)', self.canopy)
        self.assertIn("trunks.SetInstanceCustomData(index", self.canopy)
        self.assertIn("textures.Compression", self.canopy)

    def test_ground_cover_and_flowers_use_cached_biome_pbr_maps(self):
        foliage = read("godot/Scripts/World/RegionalFoliageStreamer.cs")
        self.assertIn('EotrProceduralPbrTextureFactory.Get(_regionId, "foliage")', foliage)
        self.assertIn('SetShaderParameter("albedo_texture", textures.Albedo)', foliage)
        self.assertIn('SetShaderParameter("normal_texture", textures.Normal)', foliage)
        self.assertIn('SetShaderParameter("orm_texture", textures.Orm)', foliage)
        self.assertIn('SetShaderParameter("use_albedo_texture", true)', foliage)
        self.assertIn('SetShaderParameter("use_normal_texture", true)', foliage)
        self.assertIn('SetShaderParameter("use_orm_texture", true)', foliage)
        self.assertIn('"GroundCover"', foliage)
        self.assertIn('"WildFlower"', foliage)
        self.assertIn("textures.Compression", foliage)

    def test_each_region_streams_a_quality_scaled_gpu_ambient_bird_flock(self):
        self.assertIn("RegionalWildlifeStreamer", self.builder)
        self.assertIn("wildlifeStreamer.ConfigureRegion(_region.Id)", self.builder)
        self.assertIn("new MultiMesh", self.wildlife)
        self.assertIn("UseCustomData = true", self.wildlife)
        self.assertIn("GetBirdBudget", self.wildlife)
        self.assertIn("GetFlightAltitude", self.wildlife)
        self.assertIn("ActiveWeatherProfile", self.wildlife)
        self.assertIn("world_wildlife", self.wildlife)
        for species in ("canopy_swifts", "ash_kites", "frost_gulls",
                        "marsh_herons", "rift_crows"):
            self.assertIn(species, self.wildlife)

    def test_ambient_birds_use_gpu_wing_animation_without_rigid_bodies(self):
        self.assertIn("UV2.x", self.wildlife_shader)
        self.assertIn("INSTANCE_CUSTOM.x", self.wildlife_shader)
        self.assertIn("VERTEX.y +=", self.wildlife_shader)
        self.assertIn("wing_flap_speed", self.wildlife_shader)
        self.assertNotIn("RigidBody3D", self.wildlife)
        self.assertNotIn("CharacterBody3D", self.wildlife)
        self.assertIn("CastShadow = GeometryInstance3D.ShadowCastingSetting.Off", self.wildlife)

    def test_biome_canopy_streamer_is_part_of_each_runtime_region(self):
        self.assertIn("RegionalCanopyStreamer", self.builder)
        self.assertIn("canopyStreamer.ConfigureRegion(_region.Id)", self.builder)
        self.assertIn("WorkerThreadPool.AddTask", self.canopy)
        self.assertIn("new MultiMesh", self.canopy)
        self.assertIn('AddToGroup("world_foliage", true)', self.canopy)
        self.assertIn("GetTreeBudget", self.canopy)
        self.assertIn("GetBranchCount", self.canopy)
        self.assertIn("AddBranchInstances", self.canopy)
        self.assertIn("new Basis(Vector3.Up, angle)", self.canopy)
        self.assertIn("InstancedBroadleafBranches", self.canopy)
        self.assertIn("BuildBroadleafCanopyMesh", self.canopy)
        self.assertIn("EOTR_Instanced_Broadleaf_LeafCluster", self.canopy)
        self.assertIn("new CylinderMesh", self.canopy)
        self.assertIn("TopRadius = .035f", self.canopy)
        self.assertIn("BottomRadius = .105f", self.canopy)
        self.assertNotIn("_broadleafMesh = new SphereMesh", self.canopy)
        self.assertIn("ValidateLayeredBroadleafCanopyMesh", self.canopy)
        self.assertIn("GetCanopyClusterCount", self.canopy)
        self.assertIn("OnSettingsChanged", self.canopy)

    def test_world_builder_uses_authored_lod0_streamer_without_replacing_hlod(self):
        self.assertIn("RegionalEnvironmentChunkStreamer", self.builder)
        self.assertIn("ConfigureRegion(_region.Id)", self.builder)
        self.assertIn("RegionalFoliageStreamer", self.builder)
        self.assertIn("ApplyLodRange(sourceChunk, 0f, 42f)", self.plugin)
        self.assertIn("ApplyLodRange(lodSource, ranges[index].begin, ranges[index].end)", self.plugin)
        self.assertIn("AppendFlattenedGeometry(", self.plugin)
        self.assertIn("sourceChunk, chunk,", self.plugin)
        self.assertIn("lodSource, root,", self.plugin)
        self.assertNotIn("root.AddChild(lod)", self.plugin)
        self.assertNotIn("root.AddChild(collisionRoot)", self.plugin)

    def test_streamer_uses_catalogued_4x4_chunk_scenes_and_hysteresis(self):
        self.assertIn("SpatialChunksPerAxis = 4", self.catalog)
        self.assertIn("TryGetChunkScenePath", self.catalog)
        self.assertIn("HasSpatialChunks", self.catalog)
        self.assertIn("CellsPerAxis = 4", self.streamer)
        self.assertIn("PrefetchRadiusMeters = 54f", self.streamer)
        self.assertIn("UnloadRadiusMeters = 64f", self.streamer)
        self.assertIn("DistanceSquaredToCellBounds", self.streamer)

    def test_runtime_godot_chunk_rows_map_to_mirrored_blender_source_rows(self):
        self.assertIn("GetSourceBlenderCellY(int godotCellY)", self.catalog)
        self.assertIn("SpatialChunksPerAxis - 1 - godotCellY", self.catalog)
        self.assertIn("_Chunk_X{cellX}_Y{sourceCellY}.tscn", self.catalog)
        self.assertIn("Blender's positive source Y axis becomes negative Godot Z", self.catalog)
        self.assertIn("blender_positive_y_chunk_rows_are_mirrored_to_negative_godot_z_streaming_rows",
            read("godot/Scripts/Tests/TestRunner.cs"))
        self.assertIn("chunk.location = (cell_center_x, cell_center_y, 0.0)", self.generator)

    def test_chunk_resources_load_asynchronously_and_are_instantiated_on_main_thread(self):
        self.assertIn("ResourceLoader.LoadThreadedRequest", self.streamer)
        self.assertIn("ResourceLoader.LoadThreadedGetStatus", self.streamer)
        self.assertIn("ResourceLoader.LoadThreadedGet", self.streamer)
        self.assertIn("packed.Instantiate()", self.streamer)
        self.assertIn("CountGeometry(chunkRoot)", self.streamer)
        self.assertIn("MaxConcurrentLoads = 2", self.streamer)
        self.assertIn("MaxRequestsPerFrame = 1", self.streamer)

    def test_streaming_lod0_fbx_imports_through_mobile_environment_shader_pipeline(self):
        self.assertIn('fileName.Contains("_Chunk_X"', self.post_import)
        self.assertIn('return "region_chunk_lod0"', self.post_import)
        self.assertIn('profile == "region_chunk_lod0"', self.post_import)
        self.assertIn('validateBiomeCoverage: profile != "region_chunk_lod0"', self.post_import)
        self.assertIn('"region_chunk_lod0" => (0f, 42f)', self.post_import)
        self.assertIn("ApplyOriginalEnvironmentShaders(", self.post_import)

    def test_worker_only_calculates_immutable_distance_snapshots(self):
        start = self.streamer.index("private static void CalculatePlanOnWorker")
        end = self.streamer.index("private void PollDistancePlan", start)
        worker = self.streamer[start:end]
        self.assertIn("ChunkPlanInput", worker)
        self.assertIn("job.Focus", worker)
        self.assertIn("DistanceSquared", worker)
        for forbidden in (
            "GetTree(", "ResourceLoader.", "RenderingServer.", "PhysicsServer",
            "AddChild(", "QueueFree(", "GetNode("
        ):
            self.assertNotIn(forbidden, worker)

    def test_streamer_discards_stale_requests_and_unloads_cells_outside_hysteresis(self):
        self.assertIn("pending.Generation != _streamGeneration", self.streamer)
        self.assertIn("!_desiredCells.Contains(key)", self.streamer)
        self.assertIn("DeactivateRegion()", self.streamer)
        self.assertIn("root.QueueFree()", self.streamer)
        self.assertIn("WorkerThreadPool.WaitForTaskCompletion", self.streamer)

    def test_editor_art_import_gate_uses_exact_eotr_chunk_source_filenames(self):
        self.assertIn('select $"EOTR_{region.ShortName}_AAA_Chunk_X{cellX}_Y{cellY}.fbx"', self.plugin)
        self.assertNotIn('select $"{region.ShortName}_AAA_Chunk_X{cellX}_Y{cellY}.fbx"', self.plugin)
        self.assertIn('string stem = $"EOTR_{region.ShortName}_AAA_Chunk_X{cellX}_Y{cellY}"', self.plugin)
        self.assertNotIn('string stem = $"{region.ShortName}_AAA_Chunk_X{cellX}_Y{cellY}"', self.plugin)

    def test_blender_chunks_are_centered_on_their_own_pivots_for_correct_distance_culling(self):
        start = self.generator.index("def build_spatial_chunk_mesh")
        end = self.generator.index("def export_region_spatial_chunks", start)
        chunk_builder = self.generator[start:end]
        self.assertIn("cell_center_x", chunk_builder)
        self.assertIn("cell_center_y", chunk_builder)
        self.assertIn("world_position.x - cell_center_x", chunk_builder)
        self.assertIn("world_position.y - cell_center_y", chunk_builder)
        self.assertIn("chunk.location = (cell_center_x, cell_center_y, 0.0)", chunk_builder)


if __name__ == "__main__":
    unittest.main()

    def test_all_four_expanded_regions_have_source_authored_architectural_facade_detail_passes(self):
        generator = self.generator
        workflow = read(".github/workflows/blender-region-expansion.yml")

        assert "def add_architectural_detail_pass(region_id, collection, materials, rng, props):" in generator
        for region in ("ember_scar", "frostveil", "drowned_mire", "hollow_citadel"):
            assert f'add_architectural_detail_pass("{region}", collection, materials, rng, props)' in generator
        for detail_family in (
            "Ashwatch_ColumnFlute",
            "Mine_EntranceJamb",
            "Monastery_ButtressBrace",
            "Monastery_FrontWindowFrame",
            "Observatory_RingPylon",
            "Cladding_",
            "MireHut_RoofRafter",
            "ReedwaterDock_Handrail",
            "Citadel_WestCrenel",
            "Citadel_TowerCrownRib",
            "HollowKeep_FrontWindowFrame",
            "Ossuary_ColumnCapital",
        ):
            assert detail_family in generator
        assert '"ember_scar": 70' in generator
        assert '"frostveil": 70' in generator
        assert '"drowned_mire": 140' in generator
        assert '"hollow_citadel": 110' in generator
        assert "stone if crenel % 2 else shadow" in generator
        assert "basalt if crenel % 2 else stone" not in generator
        assert 'if region_id == "frostveil":' in generator
        assert "stone, shadow, metal, accent = snow, deep_ice, true_metal, crystal" in generator
        assert "stone, shadow, metal, accent = citadel_stone, deep_shadow, true_metal, rune" in generator
        assert "stone, shadow, energy, metal, accent = peat, wood, water, wood, amber" in generator
        assert "architectural_detail_components" in generator
        assert "detail_count >= detail_minimums[region]" in workflow
        assert "original FBX/Blender assets remain byte-identical" in workflow

    def test_twelve_enterable_interiors_receive_cached_static_baked_lightmaps_on_real_pbr_surfaces(self):
        composer = read("godot/Scripts/World/RegionalInteriorComposer.cs")
        shader = read("godot/shaders/eotr_interior_surface_mobile.gdshader")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        assert "BakedInteriorLightMapCache" in composer
        assert "GetBakedInteriorLightMap(" in composer
        assert "ImageTexture.CreateFromImage(image)" in composer
        assert 'SetShaderParameter("baked_lightmap_texture", bakedLightMap)' in composer
        assert 'SetShaderParameter("baked_interior_world_origin", interiorWorldOrigin)' in composer
        assert 'SetShaderParameter("baked_light_bounds", bakedLightBounds)' in composer
        assert 'SetShaderParameter("use_baked_lightmap", true)' in composer
        assert "MODEL_MATRIX * vec4(VERTEX, 1.0)" in shader
        assert "interior_world_position - baked_interior_world_origin" in shader
        assert "baked_lightmap_texture" in shader
        assert "baked_light_strength" in shader
        assert 'private static ShaderMaterial darken(ShaderMaterial source)' in composer
        for parameter in (
            "albedo_texture", "normal_texture", "orm_texture",
            "baked_lightmap_texture", "baked_interior_world_origin",
            "baked_light_bounds", "baked_light_strength", "use_baked_lightmap",
        ):
            assert f'"{parameter}"' in composer
        assert "copy.SetShaderParameter(parameter, source.GetShaderParameter(parameter))" in composer
        assert "everyInteriorHasBakedStaticLighting" in runner
        assert "CachedBakedInteriorLightMapCount >= 5" in runner
        assert "all_twelve_cave_dungeon_and_secret_pois_build_enterable_pbr_chambers_ordered_rune_puzzles_sealed_relic_caches_return_portals_and_baked_static_lightmaps" in runner
