import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class MireHutInteriorSourceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.generator = read("Tools/Blender/generate_aaa_region_expansions.py")
        cls.post_import = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        cls.runner = read("godot/Scripts/Tests/TestRunner.cs")

    def test_stilt_hut_generator_creates_real_door_and_window_gaps(self):
        self.assertIn("def add_stilt_hut_interior(", self.generator)
        for part in ("FrontWall_", "RearWall_", "DoorHeader",
                     "RearWindowSill", "OpenDoorLeaf", "WindowFrameTop"):
            self.assertIn(part, self.generator)
        self.assertIn("rear opening admits daylight", self.generator)
        self.assertIn("door is left ajar", self.generator)

    def test_hut_interiors_have_readable_furniture_and_lighting(self):
        for prop in ("WorkTableTop", "WorkTableLeg_", "BenchSeat",
                     "RearShelf", "SupplyChest", "HangingLantern",
                     "CeramicVessel_", "DryingHerb_", "WovenFloorMat"):
            self.assertIn(prop, self.generator)

    def test_six_village_huts_use_the_dressed_interior_builder(self):
        self.assertIn('props, f"MireHut_{index}", x, y, z + .175', self.generator)
        self.assertIn("3.2, 2.6, 1.925", self.generator)
        self.assertNotIn('primitive_cube(f"MireHut_Wall_{index}"', self.generator)
        self.assertNotIn('primitive_cube(f"MireHut_Door_{index}"', self.generator)

    def test_four_reedwater_huts_use_the_dressed_interior_builder(self):
        self.assertIn('props, f"Mire_ReedwaterLanding_Hut_{index}", x, y, z + .19', self.generator)
        self.assertIn("3.7, 3.0, 2.41", self.generator)
        self.assertNotIn('primitive_cube(\n            f"Mire_ReedwaterLanding_Hut_{index}"', self.generator)

    def test_drowned_mire_collision_fbx_includes_settlement_architecture_and_opening_frames(self):
        generator = self.generator
        self.assertIn('"drowned_mire": (', generator)
        self.assertIn("collision_name_tokens_by_region = {", generator)
        for token in (
            '"_FrontWall_"', '"_RearWall_"', '"_SideWall_"',
            '"_DoorHeader"', '"_RearWindowSill"', '"_RearWindowLintel"',
            '"_DoorJamb_"', '"_OpenDoorLeaf"', '"_WindowFrame"',
            '"MireHut_Platform_"', '"MireHut_Stilt_"',
            '"Mire_ReedwaterLanding_MainDock"',
            '"Mire_ReedwaterLanding_DockPost"',
            '"Mire_ReedwaterLanding_HutPlatform_"',
            '"Mire_ReedwaterLanding_Stilt_"',
            '"Mire_Boardwalk_"', '"Mire_ReedwaterLanding_Boardwalk_"',
        ):
            self.assertIn(token, generator)
        self.assertIn('collision_sources = [collision]', generator)
        self.assertIn("collision_object.data = source_object.data.copy()", generator)
        self.assertIn("collision = join_region_meshes(", generator)
        self.assertIn('collision["eotr_mire_hut_collision_component_count"]', generator)
        self.assertIn('collision["eotr_region_architecture_collision_component_count"]', generator)
        self.assertIn("minimum_architecture_collision_by_region", generator)
        self.assertIn("architecture_collision_components < minimum_components", generator)

    def test_collision_objects_are_named_before_the_blender_view_layer_join(self):
        collision_start = self.generator.index("collision=terrain.copy()")
        collision_link = self.generator.index("collection.objects.link(collision)", collision_start)
        collision_name = self.generator.index('collision.name=f"{asset_prefix}_TerrainCollision"', collision_start)
        self.assertLess(collision_name, collision_link)

        duplicate_start = self.generator.index("collision_object = source_object.copy()")
        duplicate_name = self.generator.index(
            'collision_object.name = f"EOTR_{short_name}_Collision_{source_object.name}"',
            duplicate_start)
        duplicate_link = self.generator.index(
            "collection.objects.link(collision_object)", duplicate_start)
        self.assertLess(duplicate_name, duplicate_link)
        self.assertIn("bpy.context.view_layer.update()", self.generator)
        self.assertIn("missing_collision_objects", self.generator)

    def test_all_four_expanded_regions_export_static_architecture_collision_batches(self):
        profiles = {
            "ember_scar": (50, "Ember_Ashwatch_Platform", "Ember_ObsidianMine_Foundation"),
            "frostveil": (70, "Frostveil_WindwardMonastery_Court", "Frostveil_WindwardObservatory_Base"),
            "drowned_mire": (100, "MireHut_Platform_", "Mire_ReedwaterLanding_MainDock"),
            "hollow_citadel": (
                80, "Citadel_WestWall_",
                "HollowKeep_Interior_Floor",
                "HollowKeep_Interior_ThroneDais",
            ),
        }
        self.assertIn("collision_name_tokens_by_region = {", self.generator)
        for region, (minimum, *tokens) in profiles.items():
            self.assertIn(f'"{region}": (', self.generator)
            self.assertIn(f'"{region}": {minimum}', self.generator)
            for token in tokens:
                self.assertIn(f'"{token}"', self.generator)
        self.assertIn('collision["eotr_region_architecture_collision_component_count"]', self.generator)
        self.assertIn('collision["eotr_region_architecture_collision_minimum"]', self.generator)
        self.assertIn("ReadRegionArchitectureCollisionCount(root)", self.post_import)
        self.assertIn('IndexOf("_ARCH"', self.post_import)
        self.assertIn('IndexOf("_MIN"', self.post_import)
        self.assertIn("int.TryParse", self.post_import)
        self.assertIn("SceneState sceneState = packed.GetState()", self.runner)
        self.assertIn("nameof(StaticBody3D)", self.runner)
        self.assertIn("nameof(CollisionShape3D)", self.runner)
        self.assertIn("ReadRegionArchitectureCollisionMinimum(root)", self.post_import)
        self.assertIn("TestExpandedRegionArchitectureCollisionImports()", self.runner)

    def test_generated_collision_nodes_are_owned_by_the_imported_scene_root(self):
        start = self.post_import.index("StaticBody3D body = new()")
        end = self.post_import.index("mesh.Visible = false;", start)
        collision_builder = self.post_import[start:end]
        self.assertIn("mesh.Owner = root", collision_builder)
        self.assertIn("mesh.AddChild(body)", collision_builder)
        self.assertIn("body.Owner = root", collision_builder)
        self.assertIn("body.AddChild(shape)", collision_builder)
        self.assertIn("shape.Owner = root", collision_builder)

    def test_godot_import_turns_architecture_metadata_into_an_accepted_static_trimesh(self):
        importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("ReadMireArchitectureCollisionCount(root)", importer)
        self.assertIn("ReadRegionArchitectureCollisionCount(root)", importer)
        self.assertIn("eotr_region_architecture_collision_present", importer)
        self.assertIn("eotr_mire_hut_architecture_collision_present", importer)
        self.assertIn('Shape = mesh.Mesh.CreateTrimeshShape()', importer)
        self.assertIn("TestMireHutArchitectureCollisionImport()", runner)
        self.assertIn("architectureComponents >= 100", runner)
        self.assertIn("staticBodies > 0", runner)
        self.assertIn("shapes > 0", runner)

    def test_ten_blender_huts_receive_positioned_godot_interior_reverb_volumes(self):
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        self.assertIn("CreateDrownedMireInteriorAcoustics();", world_builder)
        self.assertIn("DrownedMireTerrainHeight(hut.X, hut.SourceY)", world_builder)
        self.assertIn("Vector3 center = new(hut.X, centerHeight, -hut.SourceY)", world_builder)
        self.assertIn("EOTR_MireHutInteriorReverb_05", world_builder)
        self.assertIn("EOTR_ReedwaterHutInteriorReverb_03", world_builder)
        # One call site serves the ten Drowned Mire hut volumes; a second serves
        # the newly authored Ashwatch, monastery and Citadel interior profiles.
        self.assertEqual(world_builder.count("CreateInteriorReverbZone("), 2)
        self.assertIn("RegionalInteriorProfiles", world_builder)
        self.assertIn("CreateRegionalInteriorPresentation();", world_builder)
        self.assertIn("CreateInteriorReflectionProbe(", world_builder)
        self.assertIn("CreateInteriorLight(", world_builder)
        self.assertIn("DrownedMireHutProfiles.Length", world_builder)
        self.assertIn("DrownedMireHutProfiles", world_builder)
        audio = read("godot/Scripts/Systems/AudioManager.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("zone.Position = parent.ToLocal(worldCenter)", audio)
        self.assertIn("interior_reverb_zone_enters_tree_with_local_transform_and_box_volume", runner)

    def test_willowhaven_hall_has_a_runtime_mesh_collision_and_open_door_acceptance_check(self):
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("BuildWillowhavenElderHall(float groundHeight)", world_builder)
        self.assertIn("CollisionShape3D", world_builder)
        self.assertIn("Rotation = rotation ?? Vector3.Zero", world_builder)
        self.assertIn("TestWillowhavenElderHallRuntime()", runner)
        self.assertIn("visualMeshes >= 75", runner)
        self.assertIn("collisionShapes >= 24", runner)
        self.assertIn("willowhaven_elder_hall_builds_walk_in_architecture_furnished_rooms_and_static_collision", runner)

    def test_willowhaven_has_a_blender_authored_walk_in_hall_with_furnished_interior_and_live_population(self):
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        generator = read("godot/art/source/generate_willowhaven_elder_hall.py")
        catalogue = read("godot/Scripts/Core/GameCatalog.cs")
        population = read("godot/Scripts/World/RegionPopulationCatalog.cs")
        for token in (
            "Willowhaven_StoneFoundation",
            "Willowhaven_TimberFloor",
            "Willowhaven_OpenDoor_Left",
            "Willowhaven_OpenDoor_Right",
            "Willowhaven_RoofShingle_",
            "Willowhaven_RootMapBoard",
            "Willowhaven_ArchiveVolume_",
            "Willowhaven_HearthFire",
            "Willowhaven_BedMattress",
            "Willowhaven_ProvisionChest",
            "Willowhaven_HangingHerbLeaf_",
            "Willowhaven_HerbPlanter_",
            "Willowhaven_ApproachStone_",
        ):
            self.assertIn(token, generator)
        self.assertIn("EOTR_VerdantReach_WillowhavenElderHall.fbx", generator)
        self.assertIn("EOTR_AAA_Region_Expansion_Source.blend", generator)
        self.assertIn("TryAttachWillowhavenElderHall", world_builder)
        self.assertIn("GD.Load<PackedScene>(WillowhavenInteriorScenePath)", world_builder)
        self.assertNotIn("BuildWillowhavenElderHall", world_builder)
        self.assertIn('new("verdant_reach", "EOTR_WillowhavenElderHall"', world_builder)
        self.assertIn('loc.verdant.willowhaven","verdant_reach"', catalogue)
        self.assertIn('new(0,.45f,-3.35f)', catalogue)
        for npc in ("npc.mira", "npc.rami", "npc.sahar", "npc.nabil", "npc.verdant.alen"):
            self.assertIn(npc, population)
        self.assertIn('new("npc.mira", new(0f, .35f, -3.0f))', population)
        self.assertIn('new("npc.sahar", new(-5.6f, .35f, -11.2f))', population)
        self.assertIn('new("npc.nabil", new(5.6f, .35f, -11.2f))', population)

    def test_willowhaven_fbx_import_keeps_visible_art_and_builds_a_trimesh_collider(self):
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        post_import = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        workflow = read(".github/workflows/blender-region-expansion.yml")
        self.assertIn('return "willowhaven_interior";', post_import)
        self.assertIn("ApplyWillowhavenInteriorCollisionProfile(scene)", post_import)
        self.assertIn("mesh.Mesh.CreateTrimeshShape()", post_import)
        self.assertIn("eotr_willowhaven_interior_collision_count", post_import)
        self.assertIn("WillowhavenInteriorScenePath", world_builder)
        self.assertIn("collisionShapes < 1", world_builder)
        self.assertIn("visibleArchitecture", runner)
        self.assertIn("eotr_willowhaven_interior_collision_count", runner)
        self.assertIn("ConcavePolygonShape3D", runner)
        self.assertIn("generate_willowhaven_elder_hall.py", workflow)
        self.assertIn("EOTR_VerdantReach_WillowhavenElderHall.fbx", workflow)

    def test_willowhaven_hall_has_a_runtime_imported_mesh_collision_acceptance_check(self):
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("TryAttachWillowhavenElderHall", world_builder)
        self.assertIn('ResourceLoader.Exists(WillowhavenInteriorScenePath, "PackedScene")', world_builder)
        self.assertIn("surfaces < 8", world_builder)
        self.assertIn("collisionShapes < 1", world_builder)
        self.assertIn("TestWillowhavenElderHallRuntime()", runner)
        self.assertIn("materialSurfaces >= 8", runner)
        self.assertIn("staticTrimesh", runner)
        self.assertIn("bodies.Length >= 1", runner)

    def test_new_mine_observatory_and_throne_hall_receive_audio_light_and_reflection_profiles(self):
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        for profile in (
            "EOTR_ObsidianMineInterior",
            "EOTR_ObservatoryShelterInterior",
            "EOTR_HollowKeepThroneHall",
        ):
            self.assertIn(profile, world_builder)
        self.assertIn('new("ember_scar", "EOTR_ObsidianMineInterior", -40f, 34f, .68f', world_builder)
        self.assertIn('new("frostveil", "EOTR_ObservatoryShelterInterior", 27.2f, -36f, .64f', world_builder)
        self.assertIn('new("hollow_citadel", "EOTR_HollowKeepThroneHall", 0f, 7f, 1.555f', world_builder)
        self.assertIn("AudioManager.Instance.CreateInteriorReverbZone(", world_builder)
        self.assertIn("CreateInteriorLight(", world_builder)
        self.assertIn("CreateInteriorReflectionProbe(", world_builder)

    def test_android_occlusion_uses_only_opening_preserving_hut_wall_panels(self):
        world_builder = read("godot/Scripts/World/WorldBuilder.cs")
        project = read("godot/project.godot")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("CreateDrownedMireInteriorOcclusion();", world_builder)
        self.assertIn("ArrayOccluder3D", world_builder)
        self.assertIn("AddOcclusionQuad(", world_builder)
        self.assertIn("frontSegmentWidth", world_builder)
        self.assertIn("rearSegmentWidth", world_builder)
        self.assertIn("doorWidth", world_builder)
        self.assertIn("windowWidth", world_builder)
        self.assertIn("HasClearDrownedMireDoorAndWindowOpenings", world_builder)
        self.assertIn("occlusion_culling/use_occlusion_culling=true", project)
        self.assertIn("android_static_occlusion_uses_one_60_panel_array_without_sealing_hut_doors_or_windows", runner)

    def test_ten_authored_hut_chests_and_source_worktable_bind_on_lod0_chunk_load(self):
        composer = read("godot/Scripts/World/DrownedMireHutGameplayComposer.cs")
        streamer = read("godot/Scripts/World/RegionalEnvironmentChunkStreamer.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn('f"{prefix}_SupplyChest"', self.generator)
        self.assertIn('f"{prefix}_SupplyChestLid"', self.generator)
        self.assertIn('props, f"MireHut_{index}"', self.generator)
        self.assertIn('props, f"Mire_ReedwaterLanding_Hut_{index}"', self.generator)
        self.assertIn("combined=join_region_meshes(collection,objects", self.generator)
        self.assertIn("GetChestRegionPosition(int profileIndex)", composer)
        self.assertIn("GetWorkTableRegionPosition()", composer)
        self.assertIn("WorldBuilder.DrownedMireTerrainHeight", composer)
        self.assertIn("RegionalEnvironmentChunkStreamer.GetCellKey(", composer)
        self.assertIn("new Vector2(position.X, position.Z)", composer)
        self.assertIn("chunkRoot.ToLocal(regionSpace.ToGlobal(regionPosition))", composer)
        self.assertNotIn("FindDescendants<MeshInstance3D>", composer)
        self.assertNotIn("AnimateOpenLid", composer)
        self.assertIn("DrownedMireHutGameplayComposer.BindChunk(", streamer)
        self.assertIn("chunkRoot, this, _regionId, key.X, key.Y", streamer)
        interactable = read("godot/Scripts/World/WorldInteractable.cs")
        self.assertIn("ConfigureTreasureCache(", composer)
        self.assertIn("WorldPersistentState.Instance.IsCacheOpened(Identifier)", interactable)
        self.assertIn("InteractableKind.CraftingStation", composer)
        self.assertIn("MireHutCraftingStationInteraction", composer)
        self.assertIn("ten_blender_hut_chests_and_original_worktable_bind_at_exact_merged_fbx_positions_and_restore_saved_open_state", runner)
        self.assertIn("interaction.CacheOpened += () => CreateCacheOpenFeedback(interaction)", composer)
        self.assertIn('Name = "CacheOpenSparkBurst"', composer)
        self.assertIn("Amount = 14", composer)
        self.assertIn("OneShot = true", composer)
        self.assertIn('Name = "CacheOpenGoldGlow"', composer)
        self.assertIn('TweenProperty(glow, "light_energy", 0f, .62f)', composer)
        self.assertIn("cache_open_uses_a_bounded_gpu_gold_burst_and_non_shadowing_fading_omni_light", runner)
        self.assertIn("WorldPersistentState.Instance.MarkCacheOpened(mirePersistentCacheId)", runner)
        self.assertIn("WorldPersistentState.Instance.Restore(mireWorldBeforeRebind)", runner)

    def test_existing_additive_export_and_source_preservation_contract_is_retained(self):
        self.assertIn("Never remove or rebuild existing collections", self.generator)
        self.assertIn("source_master_was_modified\":False", self.generator)
        self.assertIn("if len(spatial_chunks) != 64:", self.generator)
        self.assertIn("if len(records) != 80:", self.generator)


if __name__ == "__main__":
    unittest.main()
