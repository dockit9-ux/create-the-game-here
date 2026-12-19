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

    def test_six_unity_world_interactables_are_consolidated_into_typed_godot_actions(self):
        treasure = read("Assets/EchoesOfTheRift/Runtime/World/TreasureCache.cs")
        door = read("Assets/EchoesOfTheRift/Runtime/World/AncientLockedDoorInteractable.cs")
        lever = read("Assets/EchoesOfTheRift/Runtime/World/AncientLeverInteractable.cs")
        campfire = read("Assets/EchoesOfTheRift/Runtime/World/CampfireRestInteractable.cs")
        resource = read("Assets/EchoesOfTheRift/Runtime/World/ResourceNodeInteractable.cs")
        shrine = read("Assets/EchoesOfTheRift/Runtime/World/WorldShrineInteractable.cs")

        godot = read("godot/Scripts/World/WorldInteractable.cs")
        state = read("godot/Scripts/Systems/WorldPersistentState.cs")
        world = read("godot/Scripts/Systems/WorldService.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")

        # TreasureCache: atomic item grants, rollback, resource rewards, durable flag and quest event.
        self.assertIn("CanAcceptRewards", treasure)
        self.assertIn("TryRemoveItem", treasure)
        self.assertIn("MarkCacheOpened", treasure)
        self.assertIn("health.Restore(healingReward)", treasure)
        self.assertIn("resource.Restore(energyReward)", treasure)
        self.assertIn('QuestSignalBus.Publish("world.treasure_opened", 1)', treasure)
        self.assertIn("InteractableKind.Chest", godot)
        self.assertIn("private bool OpenCache()", godot)
        self.assertIn("CanAcceptChestRewards", godot)
        self.assertIn("MarkCacheOpened", godot)
        self.assertIn("TreasureCache.Configure", godot)

        # AncientLockedDoor: the key is checked but not consumed; opening is animated,
        # solid collision is disabled, trigger areas are retained and open state is saved.
        self.assertIn("inventory.Count(keyItemId) <= 0", door)
        self.assertIn("StartCoroutine(OpenDoor(interactor))", door)
        self.assertIn("!doorColliders[index].isTrigger", door)
        self.assertIn("MarkDoorOpened", door)
        self.assertIn("InteractableKind.LockedDoor", godot)
        self.assertIn("private bool OpenLockedDoor()", godot)
        self.assertIn("the key is checked but not consumed", godot)
        self.assertIn("SetDoorSolidCollisionEnabled", godot)
        self.assertIn("ApplyOpenDoorState", godot)

        # AncientLever: linked bridge restore + timed movement + stable activated flag.
        self.assertIn("IsMechanismActivated", lever)
        self.assertIn("bridge.position = bridgeRestPosition + raisedOffset", lever)
        self.assertIn("Mathf.SmoothStep", lever)
        self.assertIn("MarkMechanismActivated", lever)
        self.assertIn("InteractableKind.Lever", godot)
        self.assertIn("private bool ActivateLever()", godot)
        self.assertIn("BridgeRaiseOffset", godot)
        self.assertIn("ConfigureLever", godot)

        # Campfire: restores precisely its configured health/energy/stamina amounts.
        self.assertIn("health.Restore(healthRestore)", campfire)
        self.assertIn("energy.Restore(energyRestore)", campfire)
        self.assertIn("stamina.Restore(staminaRestore)", campfire)
        self.assertIn('QuestSignalBus.Publish("world.campfire_used", 1)', campfire)
        self.assertIn("InteractableKind.Campfire", godot)
        self.assertIn("private bool RestAtCampfire()", godot)
        self.assertIn("ConfigureCampfire", godot)
        self.assertIn("campfire_restores_only_original_configured_amounts", runner)

        # ResourceNode: capacity gate, exact quantity, visibility/collision, optional
        # respawn vs persistent drop, and additional objective signal.
        self.assertIn("inventory.CanAddItem(itemId, quantity)", resource)
        self.assertIn("TryAddItem(itemId, quantity)", resource)
        self.assertIn("SetVisible(false)", resource)
        self.assertIn("isPersistentDrop", resource)
        self.assertIn("additionalQuestSignalId", resource)
        self.assertIn("InteractableKind.Resource", godot)
        self.assertIn("private bool GatherResource()", godot)
        self.assertIn("ConfigureResource", godot)
        self.assertIn("SetResourceVisible", godot)
        self.assertIn("unity_resource_node_configure_preserves_locale_quantity_persistence_and_extra_quest_signal", runner)
        self.assertIn("persistent_resource_drop_is_saved_to_world_state", runner)

        # Shrine: discovers the location and opens the regional map, without healing.
        self.assertIn("MarkLocationDiscovered(location.LocationId)", shrine)
        self.assertIn("OpenMapForRegion(location.RegionId)", shrine)
        self.assertIn("InteractableKind.Shrine", godot)
        self.assertIn("private bool UseShrine(PlayerCharacter player)", godot)
        self.assertIn("RequestMapOpen(location.RegionId)", godot)
        self.assertIn("shrine_discovers_location_and_opens_regional_map", runner)
        self.assertIn("shrine_does_not_replace_campfire_rest_behavior", runner)

        # All persistent flags are included in the same save snapshot contract.
        for source_state in (
            "IsCacheOpened", "MarkCacheOpened",
            "IsDoorOpened", "MarkDoorOpened",
            "IsMechanismActivated", "MarkMechanismActivated",
            "IsWorldDropCollected", "MarkWorldDropCollected",
        ):
            self.assertIn(source_state, state)
        self.assertIn("world.treasure_opened", world)
        self.assertIn("RecordMechanismActivated", world)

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

    def test_region_gate_loader_lookup_is_safe_before_node_tree_attachment(self):
        source = read("godot/Scripts/World/WorldInteractable.cs")
        self.assertIn("IsInsideTree()", source)
        self.assertIn('? GetTree().GetFirstNodeInGroup("world_region_loaders")', source)
        self.assertIn(": null;", source)

    def test_interactable_audio_cue_uses_local_position_when_not_attached_to_scene_tree(self):
        source = read("godot/Scripts/World/WorldInteractable.cs")
        self.assertIn(
            "Vector3 cueOrigin = IsInsideTree() ? GlobalPosition : Position;",
            source,
        )
        self.assertIn("cue, cueOrigin + Vector3.Up * .9f", source)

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
