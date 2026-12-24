from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_authored_cave_dungeon_and_secret_map_pois_have_deterministic_interior_destinations():
    catalog = read("godot/Scripts/World/RegionalInteriorCatalog.cs")
    game_catalog = read("godot/Scripts/Core/GameCatalog.cs")
    for location_id in (
        "loc.verdant.rootbound_cavern",
        "loc.verdant.watchtower",
        "loc.ember.obsidian_mine",
        "loc.ember.ashen_forge",
        "loc.frost.blueglass_cavern",
        "loc.frost.windward_observatory",
        "loc.mire.sunken_ferry",
        "loc.mire.drowned_chapel",
        "loc.citadel.ashen_archive",
        "loc.citadel.void_vault",
        "loc.citadel.outer_ossuary",
        "loc.citadel.outer_watch",
    ):
        assert location_id in game_catalog
    assert "MapLocationKind.Cave" in catalog
    assert "MapLocationKind.Dungeon" in catalog
    assert "MapLocationKind.Secret" in catalog
    assert "InteriorData.Count < 10" in catalog
    assert "ForRegion(region.Id).Count < 2" in catalog
    assert "campaignRegionIndex * 260f" in catalog
    assert "regionIndex * 42f" in catalog


def test_mobile_interior_surface_shader_uses_biome_albedo_normal_and_orm_without_screen_reads():
    shader = read("godot/shaders/eotr_interior_surface_mobile.gdshader")
    assert "shader_type spatial" in shader
    assert "sampler2D albedo_texture" in shader
    assert "sampler2D normal_texture" in shader
    assert "sampler2D orm_texture" in shader
    assert "ALBEDO =" in shader
    assert "NORMAL_MAP =" in shader
    assert "ROUGHNESS =" in shader
    assert "METALLIC =" in shader
    assert "AO =" in shader
    assert "SCREEN_TEXTURE" not in shader
    assert "DEPTH_TEXTURE" not in shader


def test_interior_composer_creates_walkable_chambers_collision_ribs_crystals_lighting_and_caches():
    composer = read("godot/Scripts/World/RegionalInteriorComposer.cs")
    assert "BuildChamberShell(" in composer
    assert "BuildChamberDecoration(" in composer
    assert "ArchitectureCollision" in composer
    assert "BoxShape3D" in composer
    assert "ChamberFloor_" in composer
    assert "ChamberCeiling_" in composer
    assert "PassageFloor_" in composer
    assert "CarvedCeilingRib_" in composer
    assert "RiftCrystal_" in composer
    assert "InteriorAccentLight_" in composer
    assert "BuildWallRelief(root, chamber, centerZ, crystalMaterial, trimMaterial)" in composer
    assert "BuildWallSconce(root, chamber, -1, centerZ, crystalMaterial, trimMaterial, accent)" in composer
    assert "BuildWallSconce(root, chamber, 1, centerZ, crystalMaterial, trimMaterial, accent)" in composer
    assert "BuildCeilingPendant(root, chamber, centerZ, crystalMaterial, trimMaterial, accent)" in composer
    assert "BuildFloorCompass(root, chamber, centerZ, trimMaterial, accent)" in composer
    assert "WallRelief_Backplate_" in composer
    assert "WallRelief_EmblemRing_" in composer
    assert "WallSconce_Crystal_" in composer
    assert "CeilingPendant_Crystal_" in composer
    assert "FloorCompass_Ring_" in composer
    assert 'Name = "FloorCompass_EastWest_"' in composer
    assert 'Name = "FloorCompass_NorthSouth_"' in composer
    assert 'Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f)' in composer
    assert "InteriorReturnPortal" in composer
    assert "InteriorRelicCache" in composer
    assert "EotrProceduralPbrTextureFactory.Get(definition.RegionId, \"stone\", 256)" in composer
    assert "EotrProceduralPbrTextureFactory.Get(definition.RegionId, \"crystal\", 256)" in composer


def test_world_builder_adds_enterable_portals_and_persistent_indoor_returns_for_every_poi():
    builder = read("godot/Scripts/World/WorldBuilder.cs")
    composer = read("godot/Scripts/World/RegionalInteriorComposer.cs")
    assert "RegionalInteriorComposer.TryCompose(" in builder
    assert "RegionalInteriorCatalog.TryGetForLocation(" in builder
    assert "InteractableKind.InteriorEntrance" in builder
    assert "TeleportDestination = ToGlobal(" in builder
    assert "InteriorEntranceInteractionShape" in builder
    assert "InteriorEntranceVisual" in builder
    assert "TeleportDestination = regionRoot.ToGlobal(" in composer
    assert "InteractableKind.InteriorExit" in composer


def test_interior_activities_spawn_inside_cave_and_dungeon_roots_not_at_outdoor_pois():
    composer = read("godot/Scripts/World/RegionalActivityComposer.cs")
    test_runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "RegionalInteriorComposer.FindInterior(" in composer
    assert "activityHost = interiorRoot" in composer
    assert "activityPosition = interiorDefinition.ActivityPosition" in composer
    assert "activityHost.AddChild(activity)" in composer
    assert "all_twelve_cave_dungeon_and_secret_pois_build_enterable_pbr_chambers" in test_runner
    assert "interiorActivityCount == interiorCount" in test_runner


def test_player_interior_entry_and_return_update_normal_saved_world_position():
    interactable = read("godot/Scripts/World/WorldInteractable.cs")
    player = read("godot/Scripts/Actors/PlayerCharacter.cs")
    assert "InteriorEntrance, InteriorExit" in interactable
    assert "IsValidInteriorDestination()" in interactable
    assert "UseInteriorPortal(player)" in interactable
    assert "player.TeleportTo(TeleportDestination)" in interactable
    assert "GameState.Instance.PlayerPosition = destination" in player
    assert "SaveService.Instance.RequestAutosave()" in player

def test_interior_acceptance_requires_a_connected_path_from_entry_to_the_relic_chamber():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "allInteriorChamberPathsReachable" in runner
    assert "NavigationServer3D.MapGetClosestPoint(" in runner
    assert "NavigationServer3D.MapGetPath(" in runner
    assert "chamberPath.Length >= 2" in runner
    assert "all_twelve_cave_and_dungeon_navigation_paths_connect_entry_to_the_final_relic_chamber" in runner
    assert "pathPoints={chamberPath.Length}; connected={connected}" in runner



def test_every_cave_dungeon_and_secret_has_an_ordered_rune_puzzle_that_unlocks_its_relic_cache():
    composer = read("godot/Scripts/World/RegionalInteriorComposer.cs")
    interactable = read("godot/Scripts/World/WorldInteractable.cs")
    persistent = read("godot/Scripts/Systems/WorldPersistentState.cs")

    assert "BuildRunePedestal(root, definition, chamber, centerZ, accent)" in composer
    assert "ConfigureRunePedestal(puzzleId, chamber, runeCount)" in composer
    assert 'string puzzleId = "rune." + definition.LocationId' in composer
    assert 'RequiredRunePuzzleId = "rune." + definition.LocationId' in composer
    assert "RequiredRuneCount = Math.Clamp(definition.ChamberCount, 2, 4)" in composer
    assert "InteractableKind.RunePedestal" in interactable
    assert "ActivateRunePedestal()" in interactable
    assert "GetRuneSequenceProgress" in interactable
    assert "AreRequiredRunesCompleted()" in interactable
    assert 'QuestSignalBus.Publish("world.rune_sequence_completed", 1)' in interactable
    assert 'WorldPersistentState.Instance.MarkMechanismActivated(Identifier)' in interactable
    assert "ActivatedMechanismIds" in persistent
    assert "OpenedCacheIds" in persistent
    assert "هذا الرمز خامل" in interactable
    assert "Activate ancient rune" in interactable



def test_godot_runtime_suite_checks_contiguous_rune_progress_and_every_interior_cache_gate():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "interior_rune_sequence_progress_requires_contiguous_order_and_never_counts_later_steps_early" in runner
    assert "HasValidInteriorRunePuzzle(interior)" in runner
    assert "cache.RequiredRunePuzzleId == puzzleId" in runner
    assert "cache.RequiredRuneCount == runeCount" in runner

def test_every_chamber_gets_biome_colored_architecture_reliefs_sconces_pendants_and_floor_wayfinding():
    composer = read("godot/Scripts/World/RegionalInteriorComposer.cs")
    decoration = composer.split("private static void BuildChamberDecoration", 1)[1].split(
        "private static void BuildWallRelief", 1
    )[0]
    for detail in (
        "BuildWallRelief(", "BuildWallSconce(", "BuildCeilingPendant(",
        "BuildFloorCompass(", "BuildRunePedestal("
    ):
        assert detail in decoration
    assert "definition.RegionId" in composer
    assert "LightEnergy = .16f" in composer
    assert "OmniRange = 5.2f" in composer
    assert "ShadowEnabled = false" in composer
    assert "eotr_floor_compass_accent" in composer
    assert "float pendantKey = .24f" in composer
    assert "float pillarOcclusion = Mathf.Clamp(" in composer
    assert "sconceZ = centerZ - side * 2.1f" in composer
    assert "pillarShadowNorthWest" in composer
    assert "pillarShadowSouthEast" in composer


def test_interiors_generate_real_cached_static_light_textures_and_verify_every_pbr_surface_without_claiming_lightmapgi_uv2_bakes():
    composer = read("godot/Scripts/World/RegionalInteriorComposer.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "private static readonly Dictionary<string, Texture2D> BakedInteriorLightMapCache" in composer
    assert "const int resolution = 128" in composer
    assert "Image.CreateEmpty(" in composer
    assert "ImageTexture.CreateFromImage(image)" in composer
    assert "cornerOcclusion" in composer
    assert "pillarOcclusion" in composer
    assert "ceilingKey" in composer
    assert "pendantKey" in composer
    assert "westSconce" in composer
    assert "eastSconce" in composer
    assert 'material.SetShaderParameter("baked_lightmap_texture", bakedLightMap)' in composer
    assert 'material.SetShaderParameter("use_baked_lightmap", true)' in composer
    assert "OmniLight3D" in composer
    assert "ShadowEnabled = false" in composer
    assert "eotr_baked_lightmap_material_count" in composer
    assert "bakeTextureCount == interiorPbrSurfaces.Length" in runner
    assert "bakeStrengthCount == interiorPbrSurfaces.Length" in runner
    assert "everyInteriorHasBakedStaticLighting" in runner
    assert "procedurally synthesized static interior light" in composer
    assert "It is intentionally NOT represented as" in composer
    assert "Godot LightmapGIData" in composer


def test_mobile_interior_shader_uses_constant_default_lightmap_bounds_that_compile_in_godot():
    shader = read("godot/shaders/eotr_interior_surface_mobile.gdshader")
    assert "uniform vec4 baked_light_bounds = vec4(-7.0, -6.0, 0.0714286, 0.0833333);" in shader
    assert "uniform vec4 baked_light_bounds = vec4(-7.0, -6.0, 1.0 / 14.0, 1.0 / 12.0);" not in shader
    assert "uniform sampler2D baked_lightmap_texture" in shader
    assert "if (use_baked_lightmap)" in shader
    assert "baked_light_strength" in shader


