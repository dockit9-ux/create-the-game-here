import ast
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GODOT = ROOT / "godot"


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class MobilePbrMaterialPipelineTests(unittest.TestCase):
    def test_blender_region_source_generates_five_biome_pbr_libraries(self):
        source = read("Tools/Blender/generate_region_expansions.py")
        workflow = read(".github/workflows/blender-region-expansion.yml")
        tree = ast.parse(source)
        functions = {node.name for node in tree.body if isinstance(node, ast.FunctionDef)}
        required = {
            "generate_mobile_material_library",
            "generate_pbr_texture_set",
            "add_biome_microdetail",
            "foliage_card_mesh",
            "build_terrain",
            "region_materials",
            "build_ember_scar",
            "build_frostveil",
            "build_drowned_mire",
            "build_hollow_citadel",
        }
        self.assertTrue(required.issubset(functions))
        for region in (
            "verdant_reach",
            "ember_scar",
            "frostveil",
            "drowned_mire",
            "hollow_citadel",
        ):
            self.assertIn(f'"{region}"', source)
        for category in ("terrain", "stone", "wood", "metal", "crystal", "foliage"):
            self.assertIn(f'"{category}"', source)
        for texture_map in ("albedo", "normal", "detail_normal", "orm"):
            self.assertIn(f'"{texture_map}"', source)
        self.assertIn("len(texture_records) != 120", source)
        self.assertIn("image.pack()", source)
        self.assertIn("image.update()", source)
        self.assertIn("png_channel_statistics", source)
        self.assertIn("validate_texture_statistics", source)
        self.assertIn('"channel_statistics": channel_statistics', source)
        self.assertIn("dx = (right - left) * 11.5", source)
        self.assertIn("detail_dx = dx * 3.8", source)
        self.assertIn("value - .5) * .30", source)
        self.assertIn("014 * micro", source)
        self.assertIn("R=AO, G=roughness, B=metallic", source)
        self.assertIn('("Foliage", (*MATERIAL_LIBRARY[region_id]["foliage"][0], 1.0)', source)
        self.assertIn('("Wood", (*MATERIAL_LIBRARY[region_id]["wood"][0], 1.0)', source)
        self.assertIn('FrostPine_Trunk_{index}', source)
        self.assertIn('FrostPine_NeedleCluster_{index:02d}', source)
        self.assertIn('Mire_Canopy_Leaves_{index:02d}', source)
        self.assertIn('Ember_ThornFronds_{index:02d}', source)
        self.assertIn('Citadel_WallIvy_{index:02d}', source)
        self.assertIn('eotr_leaf_card_count', source)
        self.assertIn("foliage_card_mesh_count = len(foliage_card_meshes)", source)
        self.assertIn("foliage_card_count = sum(", source)
        self.assertIn('"foliage_card_mesh_count": foliage_card_mesh_count', source)
        self.assertIn('"foliage_card_count": foliage_card_count', source)
        self.assertIn('foliage_card_mesh_count"] == 18', workflow)
        self.assertIn('foliage_card_count"] == 108', workflow)
        self.assertIn('foliage_card_mesh_count"] == 32', workflow)
        self.assertIn('foliage_card_count"] == 1280', workflow)
        self.assertIn('foliage_card_count"] == 770', workflow)
        self.assertIn('foliage_card_mesh_count"] == 16', workflow)
        self.assertIn('foliage_card_count"] == 96', workflow)
        self.assertIn('UVMap', source)
        self.assertIn('Mire_Reed_{index}', source)
        self.assertIn('Citadel_RuneLichen_{index:02d}', source)

    def test_blender_source_uses_higher_density_render_terrain_and_separate_collision(self):
        source = read("Tools/Blender/generate_region_expansions.py")
        self.assertIn('resolution=112, extent=52.0', source)
        self.assertIn('resolution=120, extent=56.0', source)
        self.assertIn('resolution=112, extent=56.0', source)
        self.assertIn('resolution=112,extent=54.0', source)
        self.assertIn('"ember_scar": (52.0, 56)', source)
        self.assertIn('"frostveil": (56.0, 60)', source)
        self.assertIn('"drowned_mire": (56.0, 56)', source)
        self.assertIn('"hollow_citadel": (54.0, 56)', source)
        self.assertIn("Independent lower-density walkable terrain", source)
        self.assertIn("add_biome_microdetail", source)
        workflow = read(".github/workflows/blender-region-expansion.yml")
        self.assertIn('"LOD0": (10000, 12000)', workflow)
        self.assertIn('"LOD1": (7000, 8000)', workflow)
        self.assertIn('"LOD2": (3000, 3000)', workflow)

    def test_godot_factory_loads_every_biome_texture_and_uses_mobile_shaders(self):
        factory = read("godot/Scripts/Systems/MobilePbrMaterialFactory.cs")
        self.assertIn("HasCompleteTextureLibrary", factory)
        self.assertIn("ValidateAllTextureLibraries", factory)
        self.assertIn("TryResolveMaterialCategory", factory)
        self.assertIn("ApplyToRegion", factory)
        self.assertIn("TerrainCollision", factory)
        self.assertIn("ExcludedCollisionMeshes", factory)
        self.assertIn("res://art/regions/materials/", factory)
        self.assertIn("triplanar_pbr_orm.gdshader", factory)
        self.assertIn("foliage_wind.gdshader", factory)
        self.assertIn("water_surface.gdshader", factory)
        water_shader = read("godot/Shaders/Mobile/water_surface.gdshader")
        self.assertIn("float get_scene_thickness(vec2 screen_uv, mat4 inverse_projection)", water_shader)
        self.assertIn("get_scene_thickness(SCREEN_UV, INV_PROJECTION_MATRIX)", water_shader)
        self.assertNotIn("scene_view = INV_PROJECTION_MATRIX", water_shader)
        self.assertNotIn("get_scene_thickness()", water_shader)
        foliage_shader = read("godot/Shaders/Mobile/foliage_wind.gdshader")
        self.assertIn("NORMAL_MAP =", foliage_shader)
        self.assertIn("AO =", foliage_shader)
        self.assertIn("orm_texture", foliage_shader)
        self.assertIn('LoadRequiredTexture(regionId, "foliage", "detail_normal")', factory)
        self.assertIn('LoadRequiredTexture(regionId, "foliage", "orm")', factory)
        self.assertIn('SetShaderParameter("orm_texture"', factory)
        self.assertIn('SetShaderParameter("normal_texture"', factory)
        self.assertIn('SetShaderParameter("detail_normal_texture"', factory)
        self.assertIn('name.Contains("mooncap"', factory)
        self.assertNotIn('region == "drowned_mire" &&\n             name.Contains("energy"', factory)

    def test_world_builder_applies_materials_before_region_is_accepted(self):
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        catalog = read("godot/Scripts/World/RegionSceneCatalog.cs")
        self.assertIn("MobilePbrMaterialFactory.ApplyToRegion", builder)
        self.assertIn("materialSummary.AppliedSurfaces <= 0", builder)
        self.assertIn("MobilePbrMaterialFactory.HasCompleteTextureLibrary", catalog)
        self.assertLess(builder.index("MobilePbrMaterialFactory.ApplyToRegion"),
                        builder.index("EnvironmentReady = true"))

    def test_player_proximity_updates_shared_mobile_foliage_materials(self):
        factory = read("godot/Scripts/Systems/MobilePbrMaterialFactory.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        controller = read("godot/Scripts/World/FoliageInteractionController.cs")
        shader = read("godot/Shaders/Mobile/foliage_wind.gdshader")
        tests = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("CollectFoliageMaterials", factory)
        self.assertIn("GetSurfaceOverrideMaterial(surfaceIndex)", factory)
        self.assertIn("FoliageInteractionController", builder)
        self.assertIn("foliageInteraction.Configure(", builder)
        self.assertIn("WorldService.Instance.CurrentWeather", builder)
        self.assertIn("PositionUpdateThresholdSquared", controller)
        self.assertIn('SetShaderParameter("player_bend_enabled", 1.0f)', controller)
        self.assertIn('SetShaderParameter("player_world_position", worldPosition)', controller)
        self.assertIn("player_bend_enabled > 0.5", shader)
        self.assertIn("player_world_position", shader)
        self.assertIn("ApplyWeatherProfile", controller)
        self.assertIn('"blizzard" => (2.15f, 2.05f', controller)
        self.assertIn('"volcanic_ash" => (1.85f, 1.70f', controller)
        self.assertIn("IsActiveRegion", controller)
        self.assertIn("WorldService.Instance.CurrentWeather", builder)
        self.assertIn("weatherWindResponds", tests)
        self.assertIn("mobile_foliage_shader_bends_when_player_moves_near_authored_leaf_cards", tests)
        self.assertIn("ReleaseImportedScene", read("godot/Scripts/Actors/OriginalActorVisual.cs"))
        self.assertIn("_animationPlayer.Stop()", read("godot/Scripts/Actors/OriginalActorVisual.cs"))
        self.assertIn("_importedRoot.ProcessMode = ProcessModeEnum.Disabled", read("godot/Scripts/Actors/OriginalActorVisual.cs"))
        self.assertNotIn("_importedRoot.QueueFree()", read("godot/Scripts/Actors/OriginalActorVisual.cs"))
        self.assertNotIn("_importedRoot.Free()", read("godot/Scripts/Actors/OriginalActorVisual.cs"))
        self.assertIn("ReleaseImportedActorResources", tests)
        self.assertIn("animationPlayer.ClearCaches()", tests)
        self.assertIn("QueueNodeTreeFree(populationHost)", tests)
        self.assertIn("artRoot.QueueFree()", tests)
        self.assertIn("QueueNodeTreeFree(host)", tests)
        self.assertIn("QueueNodeTreeFree(host)", tests)
        self.assertIn("instance.Free()", tests)

    def test_blender_workflow_validates_and_copies_all_120_pbr_maps(self):
        workflow = read(".github/workflows/blender-region-expansion.yml")
        self.assertIn("feature/aaa-android-visual-gameplay-overhaul", workflow)
        self.assertIn('assert len(textures) == 120', workflow)
        self.assertIn('assert item["width"] >= 256', workflow)
        self.assertIn('stats = item.get("channel_statistics", [])', workflow)
        self.assertIn('red["stddev"] >= 0.035', workflow)
        self.assertIn('green["stddev"] >= 0.004', workflow)
        self.assertIn('maximum_range >= 0.015 and maximum_stddev >= 0.003', workflow)
        self.assertIn('maximum_range < 0.015 or maximum_stddev < 0.003', read("Tools/Blender/generate_region_expansions.py"))
        self.assertIn('godot/art/regions/materials', workflow)
        self.assertIn('shutil.copy2(source, destination)', workflow)
        self.assertIn("EOTR_Art_Source.blend", workflow)
        self.assertIn("source_master_was_modified", workflow)
        self.assertIn('assert len(manifest["assets"]) == 26', workflow)
        self.assertIn('item["type"] == "landmark-kit"', workflow)
        self.assertIn('item["poi_count"] >= 7', workflow)
        self.assertIn('len(landmark_assets) == 5', workflow)
        self.assertIn('len(interior_assets) == 5', workflow)
        self.assertIn('item["type"] == "interior-kit"', workflow)

    def test_blender_landmark_inventory_covers_all_36_catalogued_map_locations(self):
        source = read("Tools/Blender/generate_region_expansions.py")
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        tree = ast.parse(source)
        assignment = next(
            node for node in tree.body
            if isinstance(node, ast.Assign)
            and any(isinstance(target, ast.Name) and target.id == "LANDMARK_LOCATIONS"
                    for target in node.targets)
        )
        locations = ast.literal_eval(assignment.value)
        location_ids = [entry[1] for entry in locations]
        self.assertEqual(len(locations), 37)
        self.assertEqual(len(set(location_ids)), 37)
        for region_id in (
            "verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"
        ):
            self.assertGreaterEqual(sum(1 for entry in locations if entry[0] == region_id), 7)
        for location_id in location_ids:
            self.assertIn(f'"{location_id}"', catalog)
        self.assertIn("eotr_poi_location_id", source)
        self.assertIn("eotr_poi_kind", source)
        self.assertIn("use_custom_props=True", source)

    def test_blender_authors_six_collision_ready_service_buildings_in_each_region(self):
        source = read("Tools/Blender/generate_region_expansions.py")
        tree = ast.parse(source)
        assignment = next(
            node for node in tree.body
            if isinstance(node, ast.Assign)
            and any(isinstance(target, ast.Name) and target.id == "SETTLEMENT_LAYOUTS"
                    for target in node.targets)
        )
        layouts = ast.literal_eval(assignment.value)
        self.assertEqual(len(layouts), 5)
        for region_id in (
            "verdant_reach", "ember_scar", "frostveil",
            "drowned_mire", "hollow_citadel"
        ):
            self.assertIn(region_id, layouts)
            self.assertEqual(len(layouts[region_id]), 6)
            self.assertEqual(len({(entry[0], entry[1]) for entry in layouts[region_id]}), 6)
            self.assertGreaterEqual(len({entry[2] for entry in layouts[region_id]}), 4)
        self.assertIn("def build_region_settlement_kit", source)
        self.assertIn("_join_settlement_building", source)
        self.assertIn("EOTR_SETTLEMENT_", source)
        self.assertIn("export_objects = poi_objects + settlement_objects", source)
        self.assertIn('"settlement_building_count": len(settlement_objects)', source)

        pipeline = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        post_import = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        catalog = read("godot/Scripts/World/RegionSceneCatalog.cs")
        self.assertIn("Landmarks.fbx", pipeline)
        self.assertIn("AddOriginalLandmarkKit", pipeline)
        self.assertIn("CreateOriginalLandmarkColliders", pipeline)
        self.assertIn("CreateTrimeshShape()", pipeline)
        self.assertIn("mesh.CastShadow", pipeline)
        self.assertIn("region_landmarks", post_import)
        self.assertIn("ValidateLandmarkKit", post_import)
        self.assertIn("_Landmarks.fbx", catalog)
        self.assertIn("eotr_landmark_poi_count", pipeline)



    def test_last_shore_is_an_authored_drowned_mire_coast_with_beacons_and_story_defence(self):
        source = read("Tools/Blender/generate_region_expansions.py")
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        director = read("godot/Scripts/World/TideboundShoreDirector.cs")
        interactable = read("godot/Scripts/World/WorldInteractable.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        hud = read("godot/Scripts/UI/GameplayHud.cs")
        self.assertIn('"loc.mire.last_shore"', source)
        self.assertIn('"shore"', source)
        self.assertIn("EOTR_DrownedMire_ShoreSand", source)
        self.assertIn("EOTR_DrownedMire_LastShore_SandMesh", source)
        self.assertIn("EOTR_DrownedMire_LastShore_TidalWaterMesh", source)
        self.assertIn("Mire_TideBeacon_Pillar_", source)
        self.assertIn("Mire_TideBeacon_Crystal_", source)
        self.assertIn("Mire_LastShore_LanternTower", source)
        self.assertIn("Mire_LastShore_Driftwood_", source)
        self.assertIn('"loc.mire.last_shore"', catalog)
        self.assertIn('"quest.campaign.tidebound_shore"', catalog)
        self.assertIn('"world.mire.tide_beacon_activated"', catalog)
        self.assertIn('"world.mire.last_shore_cleared"', catalog)
        self.assertIn('AdditionalQuestIds: ["quest.campaign.mire_seal", "quest.campaign.tidebound_shore"]', catalog)
        self.assertIn("TideBeacon", interactable)
        self.assertIn("MarkMechanismActivated(Identifier)", interactable)
        self.assertIn("tidebound_shore_directors", hud)
        self.assertIn('if (_region.Id == "drowned_mire")', builder)
        self.assertIn("Waves.Length != 3", director)
        self.assertIn("BeaconIds.Length != 3", director)
        self.assertIn("WaveEncounterId", director)
        self.assertIn("ActivatedBeaconCount", director)

    def test_sixteen_walkable_interiors_match_world_map_locations(self):
        source = read("Tools/Blender/generate_region_expansions.py")
        game_catalog = read("godot/Scripts/Core/GameCatalog.cs")
        interior_catalog = read("godot/Scripts/World/WorldInteriorCatalog.cs")
        tree = ast.parse(source)
        assignment = next(
            node for node in tree.body
            if isinstance(node, ast.Assign)
            and any(isinstance(target, ast.Name) and target.id == "INTERIOR_LOCATIONS"
                    for target in node.targets)
        )
        interiors = ast.literal_eval(assignment.value)
        interior_ids = [item[1] for item in interiors]
        self.assertEqual(len(interiors), 16)
        self.assertEqual(len(set(interior_ids)), 16)
        expected_counts = {
            "verdant_reach": 4, "ember_scar": 3, "frostveil": 3,
            "drowned_mire": 3, "hollow_citadel": 3,
        }
        for region, expected in expected_counts.items():
            self.assertEqual(sum(1 for item in interiors if item[0] == region), expected)
        for interior_id in interior_ids:
            self.assertIn(f'"{interior_id}"', game_catalog)
            self.assertIn(f'new("{interior_id}"', interior_catalog)
        self.assertIn("build_region_interior_kit", source)
        self.assertIn("build_interior_structure", source)
        self.assertIn("eotr_interior_id", source)
        self.assertIn("eotr_interior_kind", source)
        self.assertIn("EOTR_INTERIOR_", source)

    def test_interiors_are_integrated_with_portals_save_state_and_static_collision(self):
        source = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        post_import = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        region_catalog = read("godot/Scripts/World/RegionSceneCatalog.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        portal = read("godot/Scripts/World/WorldInteriorPortal.cs")
        persistent = read("godot/Scripts/Systems/WorldPersistentState.cs")
        world = read("godot/Scripts/Systems/WorldService.cs")
        tests = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("AddOriginalInteriorKit", source)
        self.assertIn("CreateOriginalInteriorColliders", source)
        self.assertIn('"EOTR_{0}_Interiors.fbx"', source)
        self.assertIn("region_interiors", post_import)
        self.assertIn("ValidateInteriorKit", post_import)
        self.assertIn("_Interiors.fbx", region_catalog)
        self.assertIn("WorldInteriorPortal", builder)
        self.assertIn("ExitPortalPosition", builder)
        self.assertIn("TryEnterInterior", portal)
        self.assertIn("TryExitInterior", portal)
        self.assertIn("TryEnterInterior", persistent)
        self.assertIn("TryExitInterior", persistent)
        self.assertIn("InteriorReturnPosition", persistent)
        self.assertIn("float[]", persistent)
        self.assertIn("ActiveInteriorId", world)
        self.assertIn("WorldPersistentState.Instance.ActiveInteriorId", world)
        self.assertIn("OriginalWalkableInteriors", tests)
        self.assertIn("InteriorTrimeshCollision", tests)
        self.assertIn("interiorRoomMeshCount", tests)

    def test_every_walkable_room_has_unique_savebacked_gameplay_activities(self):
        catalog = read("godot/Scripts/World/WorldInteriorActivityCatalog.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        runtime_tests = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("WorldInteriorActivityComposer.Compose(this, _region.Id)", builder)
        self.assertIn("Definitions.Length < 30", catalog)
        self.assertIn("item.InteriorId + \"/\" + item.ActivityId", catalog)
        self.assertIn("WorldInteriorCatalog.All", catalog)
        self.assertIn("GameCatalog.Items.ContainsKey", catalog)
        self.assertIn("all_sixteen_interior_rooms_have_unique_persistent_gameplay_activities", runtime_tests)
        for room_id in (
            "loc.verdant.mira", "loc.verdant.rootbound_cavern", "loc.verdant.watchtower",
            "loc.verdant.willowhaven", "loc.ember.obsidian_mine", "loc.ember.ashen_forge",
            "loc.ember.ashfall_camp", "loc.frost.blueglass_cavern",
            "loc.frost.windward_observatory", "loc.frost.frostholm_refuge",
            "loc.mire.sunken_ferry", "loc.mire.drowned_chapel",
            "loc.mire.reedwater_landing", "loc.citadel.ashen_archive",
            "loc.citadel.void_vault", "loc.citadel.last_vigil"
        ):
            self.assertIn(f'"{room_id}"', catalog)
        self.assertIn("PersistentWorldDrop = true", catalog)
        validator = read("godot/tools/validate_project.py")
        self.assertIn("interior_catalog.count", validator)
        self.assertIn("== 16", validator)
        self.assertLess(
            validator.index('world_builder = (ROOT / "Scripts/World/WorldBuilder.cs")'),
            validator.index('require("InteriorPortal" in world_builder')
        )
        self.assertIn("CampfireHealthRestore = 55", catalog)
        self.assertIn("CraftingStation", catalog)
        self.assertIn("Shopkeeper", catalog)
        self.assertIn("MerchantId", catalog)
        self.assertIn("RegionPopulationCatalog.ShopkeepersFor", catalog)
        self.assertIn("WorldInteriorActivityComposer", catalog)
        population = read("godot/Scripts/World/RegionPopulationCatalog.cs")
        self.assertIn("new(280f, .45f, 274.3f)", population)
        self.assertIn("new(424.2f, .45f, 219.2f)", population)
        self.assertIn("new(505.8f, .45f, 279.55f)", population)
        self.assertIn("new(646.9f, .45f, 276.2f)", population)
        self.assertIn("new(780f, .45f, 278.6f)", population)
        self.assertIn("AddTreasureChestVisual(interactable)", catalog)
        self.assertIn("AddResourceVeinVisual(interactable, definition.ItemId)", catalog)
        self.assertIn("AddMesh(parent", catalog)
        self.assertIn("MeshInstance3D", catalog)
        self.assertIn("SetResourceVisible(false)", read("godot/Scripts/World/WorldInteractable.cs"))

    def test_all_thirty_original_settlement_buildings_are_interactive(self):
        source = read("Tools/Blender/generate_region_expansions.py")
        manifest = json.loads(read("Assets/EchoesOfTheRift/Art/Generated/Regions/EOTR_Region_Expansion_Manifest.json"))
        settlement_assets = [item for item in manifest["assets"] if item["type"] == "landmark-kit"]
        self.assertEqual(len(settlement_assets), 5)
        self.assertEqual(sum(item["settlement_building_count"] for item in settlement_assets), 30)
        composer = read("godot/Scripts/World/RegionSettlementServiceComposer.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        interactable = read("godot/Scripts/World/WorldInteractable.cs")
        quest_service = read("godot/Scripts/Systems/QuestService.cs")
        enemy = read("godot/Scripts/Actors/EnemyCharacter.cs")
        game_catalog = read("godot/Scripts/Core/GameCatalog.cs")
        self.assertIn("EOTR_SETTLEMENT_", composer)
        self.assertIn("created.Count != 6", composer)
        self.assertIn("GameCatalog.Quests.Count == 26", read("godot/Scripts/Tests/TestRunner.cs"))
        self.assertIn("RegionSettlementServiceComposer.Compose(this, _region.Id)", builder)
        for kind in (
            "home", "herbalist", "workshop", "inn", "stall", "watchpost",
            "smithy", "supply", "warmhouse", "fishery", "stilt_home",
            "reed_market", "netmaker", "apothecary", "lantern_post",
            "ruined_home", "blacksmith", "guardhouse", "market",
        ):
            self.assertIn(f'["{kind}"]', composer)
        self.assertIn("InnRest", interactable)
        self.assertIn("QuestBoard", interactable)
        self.assertIn("RestAtInn()", interactable)
        self.assertIn("CanAccept(string questId)", quest_service)
        self.assertIn("combat.enemy_defeated.region.", enemy)
        for quest_id in (
            "quest.settlement.verdant.rift_bounty",
            "quest.settlement.ember.ash_hunters",
            "quest.settlement.frost.whiteout",
            "quest.settlement.mire.lantern_patrol",
            "quest.settlement.citadel.last_guard",
        ):
            self.assertIn(f'"{quest_id}"', game_catalog)

    def test_three_dungeons_have_persistent_multifloor_progression(self):
        catalog = read("godot/Scripts/World/WorldDungeonCatalog.cs")
        state = read("godot/Scripts/Systems/WorldPersistentState.cs")
        interactable = read("godot/Scripts/World/WorldInteractable.cs")
        director = read("godot/Scripts/World/RegionalEncounterDirector.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        composer = read("godot/Scripts/World/WorldDungeonCatalog.cs")
        self.assertIn("public static class WorldDungeonComposer", composer)
        self.assertIn("public static int Compose", composer)
        runtime_tests = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertEqual(catalog.count('Create("dungeon.'), 3)
        for dungeon_id in (
            "dungeon.ember.ashen_forge",
            "dungeon.mire.drowned_chapel",
            "dungeon.citadel.ashen_archive",
        ):
            self.assertIn(f'"{dungeon_id}"', catalog)
        self.assertIn("dungeon.Floors.Count != 3", catalog)
        self.assertIn("floor.SealPositions.Length != 2", catalog)
        self.assertIn("WorldDungeonComposer.Compose(this, _region.Id)", builder)
        self.assertIn("DungeonHighestFloorReached", state)
        self.assertIn("ActiveDungeonFloor", state)
        self.assertIn("CompletedDungeonIds", state)
        self.assertIn("DungeonSigil", interactable)
        self.assertIn("DungeonStair", interactable)
        self.assertIn("WorldDungeonCatalog.CanAdvance", interactable)
        self.assertIn("WorldDungeonCatalog.TryGetByEncounter", director)
        self.assertIn("TestDungeonFloorPersistence()", runtime_tests)
        self.assertIn("floor_cleared.", director)

    def test_final_dungeon_floors_spawn_the_original_boss_echo_after_both_seals(self):
        catalog = read("godot/Scripts/World/WorldDungeonCatalog.cs")
        director = read("godot/Scripts/World/RegionalEncounterDirector.cs")
        boss = read("godot/Scripts/Actors/BossCharacter.cs")
        enemy = read("godot/Scripts/Actors/EnemyCharacter.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        expected = {
            "dungeon.ember.ashen_forge": "boss.ember_tyrant",
            "dungeon.mire.drowned_chapel": "boss.mire_oracle",
            "dungeon.citadel.ashen_archive": "boss.rift_sovereign",
        }
        for dungeon_id, boss_id in expected.items():
            self.assertIn(f'"{dungeon_id}"', catalog)
            self.assertIn(f'"{boss_id}"', catalog)
        self.assertIn("AreFloorSealsActivated", catalog)
        self.assertIn("bossArenaUnlocked", director)
        self.assertIn("dungeonBoss.IsDungeonEchoBoss = true", director)
        self.assertIn("DungeonEchoHealthMultiplier = 1.32f", director)
        self.assertIn("DungeonEchoDamageMultiplier = 1.12f", director)
        self.assertIn("bool hasAssignedBoss = !string.IsNullOrWhiteSpace(floor.BossId)", catalog)
        self.assertIn("(hasAssignedBoss &&", catalog)
        self.assertIn("IsDungeonEchoBoss", boss)
        self.assertIn("BossPhaseCount", boss)
        self.assertIn("this is not BossCharacter { IsDungeonEchoBoss: true }", enemy)
        self.assertIn("each_dungeon_final_floor_uses_its_original_three_phase_regional_boss_scene", runner)
        self.assertIn("bossArenaStillSealed", runner)
        hud = read("godot/Scripts/UI/GameplayHud.cs")
        self.assertIn("FindRelevantBoss()", hud)
        self.assertIn("IsBossRelevant(BossCharacter boss)", hud)
        self.assertIn("WorldPersistentState.Instance.ActiveDungeonId", hud)
        self.assertNotIn('GetFirstNodeInGroup("bosses")', hud)
        self.assertIn("new Vector3(-5.7f, 4.65f, 5.6f)", catalog)
        self.assertIn("new Vector3(5.7f, 9.05f, 5.6f)", catalog)
        self.assertIn("SpawnPosition.DistanceTo(dungeon.Floors[2].EncounterAnchor) >= 4.5f", runner)

    def test_three_dungeons_have_real_three_level_blender_geometry(self):
        source = read("Tools/Blender/generate_region_expansions.py")
        tree = ast.parse(source)
        self.assertIn('is_multifloor_dungeon = kind in ("forge", "chapel", "archive")', source)
        self.assertIn("Dungeon_Floor_02_Gallery", source)
        self.assertIn("Dungeon_Floor_03_Gallery", source)
        self.assertIn("Dungeon_Stair_Floor_01_Step_", source)
        self.assertIn("Dungeon_Stair_Floor_02_Step_", source)
        self.assertIn('room["eotr_floor_count"] = 3 if is_multifloor_dungeon else 1', source)
        self.assertTrue(any(
            isinstance(node, ast.FunctionDef) and node.name == "build_interior_structure"
            for node in tree.body
        ))

    def test_original_world_and_indoor_navigation_is_baked_and_followed(self):
        plugin = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        enemy = read("godot/Scripts/Actors/EnemyCharacter.cs")
        npc = read("godot/Scripts/World/NpcDailyRoutineController.cs")
        runtime_tests = read("godot/Scripts/Tests/TestRunner.cs")
        validator = read("godot/tools/validate_project.py")
        self.assertIn("NavigationServer3D.BakeFromSourceGeometryData", plugin)
        self.assertIn("OutdoorNavigationRegion", plugin)
        self.assertIn("InteriorNavigation_", plugin)
        self.assertIn("TryBakeOriginalNavigationMesh", plugin)
        self.assertIn("_navigation.GetNextPathPosition()", enemy)
        self.assertIn("SetNavigationDestination(Target.GlobalPosition)", enemy)
        self.assertIn("VelocityComputed += OnNavigationVelocityComputed", enemy)
        self.assertIn("NavigationServer3D.MapGetPath", npc)
        self.assertIn("NavigationServer3D.MapGetIterationId", npc)
        self.assertIn("_navigationPathIndex", npc)
        self.assertIn("SetPhysicsProcess(true)", npc)
        self.assertIn("override void _ExitTree()", npc)
        self.assertNotIn("NavigationAgent3D", npc)
        self.assertIn("SceneTree.SignalName.PhysicsFrame", runtime_tests)
        self.assertIn("original Blender terrain, landmarks, rooms and stairs are baked", validator)

    def test_runtime_acceptance_checks_texture_library_and_material_categories(self):
        tests = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("all_five_regions_have_complete_original_mobile_pbr_texture_libraries", tests)
        self.assertIn("original_blender_material_slots_resolve_to_mobile_pbr_foliage_and_water_shaders", tests)
        self.assertIn("summary.AppliedSurfaces == summary.Surfaces", tests)
        self.assertIn("summary.UnassignedSurfaces == 0", tests)
        self.assertIn("bool expectsFoliage", tests)
        self.assertIn("bool expectsWater", tests)
        self.assertIn("categoryCoverage", tests)
        self.assertIn("foliageBindingCoverage", tests)
        self.assertIn("CollectFoliageMaterials(artRoot)", tests)
        self.assertIn("excluded_collision_meshes=", tests)
        self.assertIn('EOTR_DrownedMire_Water', tests)
        self.assertIn('EOTR_DrownedMire_Energy', tests)
        self.assertIn('mireCrystalCategory == "crystal"', tests)


if __name__ == "__main__":
    unittest.main()
