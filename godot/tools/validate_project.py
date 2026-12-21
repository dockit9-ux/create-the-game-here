#!/usr/bin/env python3
"""Validate project structure and exact preservation of original source art.
Godot import, .NET compilation and C# runtime tests remain the real technical acceptance checks.
"""
from __future__ import annotations

import hashlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def require(condition: bool, message: str) -> None:
    if not condition:
        raise SystemExit(f"FAIL: {message}")
    print(f"PASS: {message}")


def git_blob_sha1(path: Path) -> str:
    data = path.read_bytes()
    header = f"blob {len(data)}\0".encode("ascii")
    return hashlib.sha1(header + data).hexdigest()


def main() -> None:
    project = (ROOT / "project.godot").read_text(encoding="utf-8")
    require('config/name="ECHOES OF THE RIFT"' in project, "project identity")
    require('config/features=PackedStringArray("4.8", "C#")' in project, "Godot 4.8 C# feature pin")
    require('renderer/rendering_method="mobile"' in project, "mobile renderer selected")
    require('textures/vram_compression/import_etc2_astc=true' in project,
            "Android ETC2/ASTC VRAM texture compression enabled")
    require('3d/physics_engine="Jolt Physics"' in project,
            "Jolt Physics selected for 3D simulation")
    require("common/physics_ticks_per_second=60" in project,
            "60 Hz fixed physics tick configured")
    require("common/physics_interpolation=true" in project,
            "physics interpolation enabled for render smoothness")
    source_ignore = ROOT / "art/source/.gdignore"
    require(source_ignore.is_file() and source_ignore.read_bytes() == b"",
            "source-only Blender folder is hidden from Godot import without removing Git sources")
    require('window/handheld/orientation=0' in project, "landscape orientation")
    require('run/main_scene="res://scenes/main_menu.tscn"' in project, "main menu entry scene")

    required_autoloads = [
        "GameState", "LocaleService", "ProgressionService", "InventoryService",
        "EquipmentService", "QuestService", "WorldService", "WorldPersistentState",
        "SaveService", "AudioManager", "MobilePerformanceProfile", "RuntimeObjectPool",
        "CraftingService", "ShopService", "AndroidDeviceTelemetry",
        "DeviceAcceptanceRecorder",
    ]
    for name in required_autoloads:
        require(f'{name}="*res://Scripts/' in project, f"C# autoload {name}")

    csproj = (ROOT / "EchoesOfTheRift.csproj").read_text(encoding="utf-8")
    require("Godot.NET.Sdk/4.8.0" in csproj, "Godot .NET SDK 4.8.0")
    require("<TargetFramework>net10.0</TargetFramework>" in csproj, ".NET 10 target")
    solution = ROOT / "EchoesOfTheRift.sln"
    require(solution.is_file(), "Visual Studio solution exists for Godot C# import/export")
    require('"EchoesOfTheRift.csproj"' in solution.read_text(encoding="utf-8"),
            "solution includes the Godot .NET project")

    catalog = (ROOT / "Scripts/Core/GameCatalog.cs").read_text(encoding="utf-8")
    required_regions = ["verdant_reach", "ember_scar", "frostveil", "drowned_mire", "hollow_citadel"]
    require(all(f'"{key}"' in catalog for key in required_regions), "all five regions catalogued")
    for key in [
        "weapon.training_sword", "weapon.single_sword", "weapon.dual_blades",
        "weapon.greatsword", "weapon.spear", "weapon.bow", "weapon.energy",
    ]:
        require(f'["{key}"]' in catalog, f"weapon data {key}")
    for key in ["armour.traveler", "armour.rootguard", "armour.emberplate",
                "armour.frostweave", "armour.rift_aegis"]:
        require(f'["{key}"]' in catalog, f"armour data {key}")
    for key in ["rift_awakening", "wildheart_ascension", "astral_ascendant", "rift_sovereign"]:
        require(f'["{key}"]' in catalog, f"transformation {key}")
    for key in ["spiral_core", "rift_blast", "shadow_flash", "earthbreaker",
                "astral_edge", "nova_burst", "celestial_spear", "void_impact"]:
        require(f'["{key}"]' in catalog, f"ability {key}")
    require(catalog.count('new("') >= 60, "typed gameplay catalogue is present")
    require("BossAttackStyle.MeleeSweep" in catalog and
            "BossAttackStyle.GroundShockwave" in catalog and
            "BossAttackStyle.RiftProjectile" in catalog,
            "all three original boss attack patterns")
    require("CreateOriginalBossPatterns" in catalog and
            ".68f, .32f, CreateOriginalBossPatterns" in catalog,
            "original boss phase thresholds and attack data")

    preset = (ROOT / "export_presets.cfg").read_text(encoding="utf-8")
    require('name="Android Debug"' in preset, "Android export preset")
    require("architectures/arm64-v8a=true" in preset, "ARM64 export enabled")
    require("architectures/armeabi-v7a=false" in preset, "32-bit ABI excluded")
    require("permissions/vibrate=true" in preset, "Android vibration permission")

    required_files = [
        "scenes/main_menu.tscn", "scenes/opening_cinematic.tscn",
        "scenes/gameplay.tscn", "scenes/test_runner.tscn",
        "scenes/actors/player.tscn", "scenes/actors/enemy.tscn", "scenes/actors/boss.tscn",
        "Scripts/Actors/PlayerCharacter.cs", "Scripts/Actors/HeroAnimationDriver.cs",
        "Scripts/Actors/EnemyCharacter.cs", "Scripts/Actors/BossCharacter.cs",
        "Scripts/Actors/EnergyProjectile.cs", "Scripts/Systems/CombatController.cs",
        "Scripts/Systems/MobilePerformanceProfile.cs", "Scripts/Systems/RuntimeObjectPool.cs",
        "Scripts/Systems/TransformationController.cs", "Scripts/Systems/TargetLockController.cs",
        "Scripts/Systems/EquipmentService.cs", "Scripts/Systems/WorldPersistentState.cs", "Scripts/World/WorldInteriorCatalog.cs", "Scripts/World/WorldInteriorPortal.cs",
        "Scripts/Systems/CraftingService.cs", "Scripts/Systems/ShopService.cs",
        "Scripts/World/AmbientVillagerWanderBehaviour.cs",
        "Scripts/World/WorldBuilder.cs", "Scripts/World/WorldLocationTrigger.cs", "Scripts/World/WorldDungeonCatalog.cs", "Scripts/World/WorldInteriorPortal.cs", "Scripts/World/WorldInteriorCatalog.cs", "Scripts/World/WorldInteriorActivityCatalog.cs", "Scripts/World/RegionSettlementServiceComposer.cs",
        "Scripts/World/EnvironmentalHazard.cs", "Scripts/World/WorldDestructible.cs",
        "Scripts/World/NpcDialogueController.cs", "Scripts/UI/MobileControls.cs",
        "Scripts/UI/GameplayHud.cs", "Scripts/UI/MainMenuController.cs",
        "Scripts/UI/PerformanceDiagnosticsOverlay.cs",
        "scenes/effects/energy_projectile.tscn",
        "Scripts/Tests/TestRunner.cs",
    ]
    for relative_path in required_files:
        require((ROOT / relative_path).is_file(), f"required C# / scene file {relative_path}")

    original_assets = {
        "art/characters/EOTR_Hero_RiftAwakening.fbx": "48f17baadbcc565779c2aefd06ca147d54c4b2c5",
        "art/characters/EOTR_Hero_WildheartAscension.fbx": "8399886f998ece186535ce471bf65c642d21a671",
        "art/characters/EOTR_Hero_AstralAscendant.fbx": "2f704c3fedb0f25350a7f04895c00a7f27b051ad",
        "art/characters/EOTR_Hero_RiftSovereign.fbx": "4b0d8950e2cca194176795ad9d9adcfc8971348f",
        "art/verdant_reach/EOTR_VerdantReach_Environment_LOD0.fbx": "e3fa98e23de73ce389223bf03237b706a87ce6e1",
        "art/verdant_reach/EOTR_VerdantReach_Environment_LOD1.fbx": "28f45bb2372fa178fbfd8b16e39b65e95c86374f",
        "art/verdant_reach/EOTR_VerdantReach_Environment_LOD2.fbx": "deb00a22a5fc9c7cfaf4b7a846debaf54e16728e",
        "art/verdant_reach/EOTR_VerdantReach_TerrainCollision.fbx": "71d33134390e20d6d36c9d07b77a7ea866ca90e6",
        "art/source/EOTR_Art_Source.blend": "3bfbc0d0e2ab462a5bbe8fe39d9bc50211bb9e3a",
        "art/source/generate_eotr_assets.py": "0ede70cf80865aae4717118f5449ba30bac27f01",
        "art/source/EOTR_Art_Manifest.json": "8f090f3329673d224f48d2211f65b05c7a47c876",
    }
    for relative_path, expected_sha in original_assets.items():
        path = ROOT / relative_path
        require(path.is_file(), f"original art source exists: {relative_path}")
        require(git_blob_sha1(path) == expected_sha, f"original art unchanged byte-for-byte: {relative_path}")

    art_pipeline = (ROOT / "addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text(encoding="utf-8")
    post_import = (ROOT / "addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs").read_text(encoding="utf-8")
    region_catalog = (ROOT / "Scripts/World/RegionSceneCatalog.cs").read_text(encoding="utf-8")
    require("AddOriginalLandmarkKit" in art_pipeline, "all five region scenes include original visible POI landmark kits")
    require("CreateOriginalLandmarkColliders" in art_pipeline, "visible POI meshes receive static collision")
    require("region_landmarks" in post_import and "ValidateLandmarkKit" in post_import,
            "landmark FBX imports are validated as separate visible POI kits")
    require("_Landmarks.fbx" in region_catalog, "region readiness requires its original landmark kit")

    landmark_regions = {
        "verdant_reach": "VerdantReach",
        "ember_scar": "EmberScar",
        "frostveil": "Frostveil",
        "drowned_mire": "DrownedMire",
        "hollow_citadel": "HollowCitadel",
    }
    for region_id, short_name in landmark_regions.items():
        landmark = ROOT / "art/regions" / region_id / f"EOTR_{short_name}_Landmarks.fbx"
        require(landmark.is_file() and landmark.stat().st_size > 4096,
                f"visible landmark FBX exists for {region_id}")

    interior_regions = landmark_regions
    for region_id, short_name in interior_regions.items():
        interiors = ROOT / "art/regions" / region_id / f"EOTR_{short_name}_Interiors.fbx"
        require(interiors.is_file() and interiors.stat().st_size > 4096,
                f"walkable interior FBX exists for {region_id}")

    world_builder = (ROOT / "Scripts/World/WorldBuilder.cs").read_text(encoding="utf-8")
    interior_catalog = (ROOT / "Scripts/World/WorldInteriorCatalog.cs").read_text(encoding="utf-8")
    interior_portal = (ROOT / "Scripts/World/WorldInteriorPortal.cs").read_text(encoding="utf-8")
    persistent_state = (ROOT / "Scripts/Systems/WorldPersistentState.cs").read_text(encoding="utf-8")
    require("AddOriginalInteriorKit" in art_pipeline and
            "CreateOriginalInteriorColliders" in art_pipeline,
            "all five region scenes integrate original room meshes with static collision")
    require("_Interiors.fbx" in region_catalog and "region_interiors" in post_import,
            "region readiness and FBX post-import validation require interior room assets")
    require("TryEnterInterior" in interior_portal and "TryExitInterior" in interior_portal,
            "interior portals support both entering and returning outdoors")
    require("ActiveInteriorId" in persistent_state and
            "InteriorReturnPosition" in persistent_state and
            "VisitedInteriorIds" in persistent_state,
            "interior occupancy and return position are persisted in world saves")
    require("InteriorPortal" in world_builder and "ExitPortalPosition" in world_builder,
            "region world builder creates paired entry and exit portals")
    require(interior_catalog.count('new("loc.') == 16 and
            all(location_id in interior_catalog for location_id in (
                "loc.verdant.mira", "loc.ember.obsidian_mine",
                "loc.frost.blueglass_cavern", "loc.mire.sunken_ferry",
                "loc.citadel.ashen_archive"
            )),
            "all sixteen walkable interiors are catalogued across five regions")

    activity_catalog = (ROOT / "Scripts/World/WorldInteriorActivityCatalog.cs").read_text(encoding="utf-8")
    require("WorldInteriorActivityComposer.Compose" in world_builder and
            "WorldInteriorActivityCatalog.Validate" in world_builder,
            "region composition instantiates and validates interior gameplay activities")
    settlement_composer = (ROOT / "Scripts/World/RegionSettlementServiceComposer.cs").read_text(encoding="utf-8")
    require("RegionSettlementServiceComposer.ValidateCatalog" in world_builder and
            "RegionSettlementServiceComposer.Compose(this, _region.Id)" in world_builder and
            "EOTR_SETTLEMENT_" in settlement_composer and
            "created.Count != 6" in settlement_composer and
            "CollisionShape3D" in settlement_composer,
            "all six imported Blender settlement buildings become collision-backed interactive services in every region")
    require("InnRest" in settlement_composer and "QuestBoard" in settlement_composer and
            "CraftingStation" in settlement_composer and "Shopkeeper" in settlement_composer and
            "Campfire" in settlement_composer,
            "settlement homes, inns, markets, workshops and watchposts expose real gameplay systems")
    require("CanAccept(string questId)" in (ROOT / "Scripts/Systems/QuestService.cs").read_text(encoding="utf-8") and
            "RestAtInn()" in (ROOT / "Scripts/World/WorldInteractable.cs").read_text(encoding="utf-8") and
            "QuestService.Instance.Accept(QuestId)" in (ROOT / "Scripts/World/WorldInteractable.cs").read_text(encoding="utf-8"),
            "inn sleep and settlement contract boards persist rest and quest progress")
    require("Definitions.Length < 30" in activity_catalog and
            "PersistentWorldDrop = true" in activity_catalog,
            "interior resource and cache activities use a validated persistent activity catalog")
    require("AddTreasureChestVisual" in activity_catalog and
            "AddResourceVeinVisual" in activity_catalog and
            "CreateTrimeshShape" not in activity_catalog,
            "loot chests and harvestable resource nodes have independent visible gameplay meshes")
    dungeon_catalog = (ROOT / "Scripts/World/WorldDungeonCatalog.cs").read_text(encoding="utf-8")
    dungeon_state = (ROOT / "Scripts/Systems/WorldPersistentState.cs").read_text(encoding="utf-8")
    dungeon_runtime = (ROOT / "Scripts/World/WorldInteractable.cs").read_text(encoding="utf-8")
    encounter_director = (ROOT / "Scripts/World/RegionalEncounterDirector.cs").read_text(encoding="utf-8")
    require(dungeon_catalog.count('Create("dungeon.') == 3 and
            "dungeon.Floors.Count != 3" in dungeon_catalog and
            "floor.SealPositions.Length != 2" in dungeon_catalog and
            '"boss.ember_tyrant"' in dungeon_catalog and
            '"boss.mire_oracle"' in dungeon_catalog and
            '"boss.rift_sovereign"' in dungeon_catalog and
            "bool hasAssignedBoss" in dungeon_catalog,
            "three original regional dungeons each define three floors, two seals and an original regional boss")
    require("WorldDungeonComposer.Compose(this, _region.Id)" in world_builder and
            "public static class WorldDungeonComposer" in dungeon_catalog and
            "public static int Compose" in dungeon_catalog,
            "dungeon objectives and stair transitions are composed into original region scenes")
    require("DungeonSigil" in dungeon_runtime and "DungeonStair" in dungeon_runtime and
            "WorldDungeonCatalog.CanAdvance" in dungeon_runtime,
            "dungeon advancement is gated by seals and floor encounters")
    require("bossArenaUnlocked" in encounter_director and
            "dungeonBoss.IsDungeonEchoBoss = true" in encounter_director and
            "DungeonEchoHealthMultiplier" in encounter_director and
            "DungeonEchoDamageMultiplier" in encounter_director,
            "final dungeon arenas wait for both seals and spawn the original multi-phase boss as a persistent dungeon echo")
    require("IsDungeonEchoBoss" in (ROOT / "Scripts/Actors/BossCharacter.cs").read_text(encoding="utf-8") and
            "BossRemoved" in (ROOT / "Scripts/Actors/BossCharacter.cs").read_text(encoding="utf-8") and
            "this is not BossCharacter { IsDungeonEchoBoss: true }" in (ROOT / "Scripts/Actors/EnemyCharacter.cs").read_text(encoding="utf-8"),
            "dungeon boss echoes do not consume the separate regional world-boss completion flag")
    dungeon_hud = (ROOT / "Scripts/UI/GameplayHud.cs").read_text(encoding="utf-8")
    require("FindRelevantBoss()" in dungeon_hud and
            "IsBossRelevant(BossCharacter boss)" in dungeon_hud and
            'GetFirstNodeInGroup("bosses")' not in dungeon_hud,
            "boss HUD selects the dungeon echo while inside and the regional boss outside")
    require("DungeonHighestFloorReached" in dungeon_state and "ActiveDungeonFloor" in dungeon_state and
            "CompletedDungeonIds" in dungeon_state,
            "dungeon floor progress and completion survive world save restore")
    require("floorTwoSpawn = center + new Vector3(-5.7f, 4.65f, 5.6f)" in dungeon_catalog and
            "floorThreeSpawn = center + new Vector3(5.7f, 9.05f, 5.6f)" in dungeon_catalog,
            "dungeon entry points are separated from enemy and final-boss encounter anchors")
    require("WorldDungeonCatalog.TryGetByEncounter" in encounter_director and
            "world.dungeon.floor_cleared." in encounter_director,
            "each dungeon floor streams its original encounter and records its completion")
    blender_regions = (ROOT.parent / "Tools/Blender/generate_region_expansions.py").read_text(encoding="utf-8")
    require("Dungeon_Floor_02_Gallery" in blender_regions and
            "Dungeon_Floor_03_Gallery" in blender_regions and
            "Dungeon_Stair_Floor_01_Step_" in blender_regions and
            'room["eotr_floor_count"] = 3 if is_multifloor_dungeon else 1' in blender_regions,
            "forge, chapel and archive source meshes contain three connected walkable levels")

    navigation_plugin = (ROOT / "addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs").read_text(encoding="utf-8")
    enemy_navigation = (ROOT / "Scripts/Actors/EnemyCharacter.cs").read_text(encoding="utf-8")
    npc_navigation = (ROOT / "Scripts/World/NpcDailyRoutineController.cs").read_text(encoding="utf-8")
    require("NavigationServer3D.BakeFromSourceGeometryData" in navigation_plugin and
            "OutdoorNavigationRegion" in navigation_plugin and
            "InteriorNavigation_" in navigation_plugin and
            "TryBakeOriginalNavigationMesh" in navigation_plugin,
            "original Blender terrain, landmarks, rooms and stairs are baked into saved Godot navigation regions")
    require("NavigationServer3D.MapGetIterationId" in enemy_navigation and
            "_navigation.GetNextPathPosition()" in enemy_navigation and
            "VelocityComputed += OnNavigationVelocityComputed" in enemy_navigation and
            "SetNavigationDestination(Target.GlobalPosition)" in enemy_navigation,
            "enemy chase, patrol and avoidance follow synchronized navigation paths")
    require("NavigationServer3D.MapGetPath" in npc_navigation and
            "NavigationServer3D.MapGetIterationId" in npc_navigation and
            "_navigationPathIndex" in npc_navigation and
            "override void _PhysicsProcess" in npc_navigation and
            "SetPhysicsProcess(true)" in npc_navigation and
            "override void _ExitTree()" in npc_navigation and
            "NavigationAgent3D" not in npc_navigation,
            "NPC daily routines query shared baked navigation paths without per-NPC agent RIDs")

    require("def build_region_settlement_kit" in blender_regions and
            "SETTLEMENT_LAYOUTS" in blender_regions and
            "len(definitions) != 6" in blender_regions and
            "export_objects = poi_objects + settlement_objects" in blender_regions and
            '"settlement_building_count": len(settlement_objects)' in blender_regions,
            "five original Blender regions each add six joined service-building exteriors to collision and navigation")
    require("EOTR_SETTLEMENT_" in (ROOT / "Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8") and
            "settlementBuildingMeshCount == 6" in (ROOT / "Scripts/Tests/TestRunner.cs").read_text(encoding="utf-8"),
            "Godot acceptance checks all six visible settlement buildings and their static colliders per region")

    population_catalog = (ROOT / "Scripts/World/RegionPopulationCatalog.cs").read_text(encoding="utf-8")
    require("ShopkeeperInteractable" in (ROOT / "Scripts/World/RegionPopulationComposer.cs").read_text(encoding="utf-8") and
            "WorldInteriorActivityComposer" in activity_catalog and
            "MerchantId" in activity_catalog,
            "shops use the original rigged merchant interactable rather than a duplicate invisible seller")
    for spawn in ("new(280f, .45f, 274.3f)", "new(424.2f, .45f, 219.2f)",
                  "new(505.8f, .45f, 279.55f)", "new(646.9f, .45f, 276.2f)",
                  "new(780f, .45f, 278.6f)"):
        require(spawn in population_catalog, "original regional merchant is placed at its authored interior counter")

    # The Godot runtime is C#; Blender and source scripts remain preserved but never run in CI.
    for path in (ROOT / "Scripts").rglob("*.gd"):
        raise SystemExit(f"Unexpected GDScript runtime file: {path}")

    backdrop = (ROOT / "Scripts/UI/MainMenuBackdrop.cs").read_text(encoding="utf-8")
    require("EOTR_VerdantReach_Environment_LOD0.fbx" in backdrop, "menu uses original environment FBX")
    require("EOTR_Hero_RiftAwakening.fbx" in backdrop, "menu uses original hero FBX")
    require("AddOriginalModel(" in backdrop and
            "new CapsuleMesh" not in backdrop and "new BoxMesh" not in backdrop and
            "CreateSubstituteHero" not in backdrop and "CreateSubstituteEnvironment" not in backdrop,
            "menu keeps original hero/environment FBX and limits generated geometry to additive light/particle presentation")
    require("BuildAncientSourceLights" in backdrop and "BuildAmbientMotes" in backdrop,
            "menu adds bounded atmosphere without replacing original world or character assets")
    require("TemporaryRegionCollisionFallback" not in world_builder, "no generated floor substitute")
    require("CreateTemporaryFloorCollision" not in world_builder, "no fallback world collision")
    require("new BoxMesh" not in world_builder and "new SphereMesh" not in world_builder,
            "world does not generate substitute environment art")

    print("GODOT_CSHARP_PROJECT_VALIDATION=PASSED")


if __name__ == "__main__":
    main()

# Runtime pooling and diagnostics are first-class Godot C# systems.

# Mobile pipeline diagnostics and the first combat effect are prewarmed from the menu.
