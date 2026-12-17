import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class WorldPersistenceTests(unittest.TestCase):
    def test_v6_save_migrates_to_v8_without_skipping_older_migrations(self):
        data = read("Assets/EchoesOfTheRift/Runtime/Save/GameSaveData.cs")
        service = read("Assets/EchoesOfTheRift/Runtime/Save/SaveService.cs")
        self.assertIn("schemaVersion = 8", data)
        self.assertIn("CurrentSchemaVersion = 8", service)
        self.assertIn("loaded.schemaVersion = 6", service)
        self.assertIn("if (loaded.schemaVersion == 6)", service)
        self.assertIn("loaded.openedCacheIds = Array.Empty<string>()", service)
        self.assertIn("loaded.schemaVersion = 7", service)
        self.assertIn("if (loaded.schemaVersion == 7)", service)
        self.assertIn("loaded.schemaVersion = CurrentSchemaVersion", service)

    def test_world_state_roundtrips_four_interactable_categories(self):
        source = read("Assets/EchoesOfTheRift/Runtime/World/WorldPersistentState.cs")
        for key in ("openedCacheIds", "openedDoorIds", "activatedMechanismIds", "destroyedObjectIds", "collectedWorldDropIds"):
            self.assertIn(key, source)
            self.assertIn("data." + key, source)

    def test_player_save_controller_wires_capture_and_restore(self):
        source = read("Assets/EchoesOfTheRift/Runtime/Save/PlayerSaveController.cs")
        self.assertIn("GetComponent<WorldPersistentState>()", source)
        self.assertIn("worldPersistentState?.Capture(data)", source)
        self.assertIn("worldPersistentState?.Restore(data)", source)

    def test_world_discovery_trigger_configure_contracts_match_unity_sources(self):
        region_spawn_unity = read("Assets/EchoesOfTheRift/Runtime/World/RegionSpawnPoint.cs")
        region_trigger_unity = read("Assets/EchoesOfTheRift/Runtime/World/RegionDiscoveryTrigger.cs")
        location_trigger_unity = read("Assets/EchoesOfTheRift/Runtime/World/WorldMapDiscoveryTrigger.cs")
        region_spawn_godot = read("godot/Scripts/World/RegionSpawnPoint.cs")
        region_trigger_godot = read("godot/Scripts/World/RegionDiscoveryTrigger.cs")
        location_trigger_godot = read("godot/Scripts/World/WorldLocationTrigger.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("public void Configure(string id)", region_spawn_unity)
        self.assertIn("public void Configure(string regionId)", region_spawn_godot)
        self.assertIn("public void Configure(string id)", region_trigger_unity)
        self.assertIn("public void Configure(string regionId)", region_trigger_godot)
        self.assertIn("public void Configure(WorldMapLocationDefinition definition, WorldDiscoveryState discovery)", location_trigger_unity)
        self.assertIn("public void Configure(MapLocationDefinition? location, WorldService? discoveryService)", location_trigger_godot)
        self.assertIn("public bool DiscoverNow()", region_trigger_godot)
        self.assertIn("public bool DiscoverNow()", location_trigger_godot)
        self.assertIn("explicitMapTriggerConfigurationParity", runner)
        self.assertIn("unity_region_spawn_and_discovery_components_preserve_runtime_configure_contracts", runner)

    def test_world_interactables_mark_and_restore_stable_ids(self):
        chest = read("Assets/EchoesOfTheRift/Runtime/World/TreasureCache.cs")
        door = read("Assets/EchoesOfTheRift/Runtime/World/AncientLockedDoorInteractable.cs")
        lever = read("Assets/EchoesOfTheRift/Runtime/World/AncientLeverInteractable.cs")
        rock = read("Assets/EchoesOfTheRift/Runtime/World/DestructibleWorldObject.cs")
        drop = read("Assets/EchoesOfTheRift/Runtime/World/ResourceNodeInteractable.cs")
        self.assertIn("MarkCacheOpened(persistentId)", chest)
        self.assertIn("IsCacheOpened(persistentId)", chest)
        self.assertIn("MarkDoorOpened(persistentId)", door)
        self.assertIn("IsDoorOpened(persistentId)", door)
        self.assertIn("MarkMechanismActivated(persistentId)", lever)
        self.assertIn("IsMechanismActivated(persistentId)", lever)
        self.assertIn("MarkObjectDestroyed(persistentId)", rock)
        self.assertIn("IsObjectDestroyed(persistentId)", rock)
        self.assertIn("EnsurePendingDrop()", rock)
        self.assertIn("dropSpawned", rock)
        self.assertIn("MarkWorldDropCollected(persistentId)", drop)
        self.assertIn("IsWorldDropCollected(persistentId)", drop)

    def test_scene_builder_assigns_region_qualified_ids(self):
        source = read("Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs")
        for key in ("verdant.cache.intro", "verdant.door.ruins.main",
                    "verdant.mechanism.bridge.north", "verdant.rock.iron.deposit"):
            self.assertIn(key, source)

    def test_godot_world_discovery_ports_configure_events_restore_and_quest_signal_parity(self):
        unity_region_trigger = read("Assets/EchoesOfTheRift/Runtime/World/RegionDiscoveryTrigger.cs")
        unity_spawn_point = read("Assets/EchoesOfTheRift/Runtime/World/RegionSpawnPoint.cs")
        unity_map_trigger = read("Assets/EchoesOfTheRift/Runtime/World/WorldMapDiscoveryTrigger.cs")
        godot_world = read("godot/Scripts/Systems/WorldService.cs")
        godot_region_trigger = read("godot/Scripts/World/RegionDiscoveryTrigger.cs")
        godot_spawn_point = read("godot/Scripts/World/RegionSpawnPoint.cs")
        godot_map_trigger = read("godot/Scripts/World/WorldLocationTrigger.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        self.assertIn("public void Configure(string id)", unity_region_trigger)
        self.assertIn("public void Configure(string regionId)", godot_region_trigger)
        self.assertIn("RegionDiscovered?.Invoke(id)", godot_world)
        self.assertIn("public bool IsRegionDiscovered(string regionId)", godot_world)
        self.assertIn("public void Configure(string regionId)", godot_spawn_point)
        self.assertIn("public void Configure(MapLocationDefinition? location)", godot_map_trigger)
        self.assertIn("public void Configure(string locationId)", godot_map_trigger)
        self.assertIn("public bool DiscoverNow()", godot_map_trigger)
        self.assertIn("public bool IsLocationDiscovered(string locationId)", godot_world)
        self.assertIn('QuestSignalBus.Publish("world.location_discovered", 1)', godot_world)
        self.assertIn('QuestSignalBus.Publish("world.location_discovered." + locationId, 1)', godot_world)
        self.assertIn("WorldService.Instance.DiscoverLocation(LocationId)", godot_map_trigger)
        self.assertIn("WorldService.Instance.RegionDiscovered += onRegionDiscovered", runner)
        self.assertIn("world_map_discovery_trigger_emits_broad_and_location_specific_quest_signals_once", runner)
        self.assertIn("unity_region_spawn_and_discovery_components_preserve_runtime_configure_contracts", runner)

        # Snapshot restoration must reject unknown serialized IDs just as Unity's
        # WorldDiscoveryState.Restore only accepts known region/location definitions.
        self.assertIn("GameCatalog.MapLocations.Any(location =>", godot_world)
        self.assertIn("GameCatalog.Bosses.Any(boss =>", godot_world)
        self.assertIn("ActivatedShrines = (snapshot.ActivatedShrines ?? [])", godot_world)


if __name__ == "__main__":
    unittest.main()
