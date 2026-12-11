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


if __name__ == "__main__":
    unittest.main()
