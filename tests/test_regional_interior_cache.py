import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionalInteriorTreasureCacheTests(unittest.TestCase):
    def test_world_builder_only_binds_cache_profiles_and_does_not_generate_environment_geometry(self):
        world = read("godot/Scripts/World/WorldBuilder.cs")
        self.assertIn("CreateRegionalInteriorTreasureCaches(artRoot)", world)
        self.assertIn("RegionalInteriorTreasureCacheComposer.Attach", world)
        self.assertNotIn("new BoxMesh", world)
        self.assertNotIn("new SphereMesh", world)

    def test_separate_cache_composer_authors_a_persistent_region_reward_chest(self):
        composer = read("godot/Scripts/World/RegionalInteriorTreasureCacheComposer.cs")
        interactable = read("godot/Scripts/World/WorldInteractable.cs")
        for token in (
            "cache.interior.", "world_interior_treasure_cache",
            "ChestLid", "ChestRiftSigil", "ChestLidFrontIron",
            "item.healing_herb", "item.ember_core", "item.frost_essence",
            "item.rift_shard", "item.ancient_key", "item.vault_seal_key",
            "ConfigureTreasureCache", "CollisionShape3D",
        ):
            self.assertIn(token, composer)
        self.assertIn("WorldPersistentState.Instance.IsCacheOpened(Identifier)", interactable)
        self.assertIn("WorldPersistentState.Instance.MarkCacheOpened(Identifier)", interactable)
        self.assertIn("PlayTreasureChestOpenPresentation()", interactable)

    def test_every_preserved_and_additive_walk_in_room_has_one_profile_reward_cache(self):
        world = read("godot/Scripts/World/WorldBuilder.cs")
        tests = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("GetRegionalInteriorTreasureCacheCount", world)
        self.assertIn("GetRegionalInteriorTreasureCacheCount(\"verdant_reach\") == 3", tests)
        self.assertIn("GetRegionalInteriorTreasureCacheCount(\"ember_scar\") == 3", tests)
        self.assertIn("GetRegionalInteriorTreasureCacheCount(\"frostveil\") == 3", tests)
        self.assertIn("GetRegionalInteriorTreasureCacheCount(\"drowned_mire\") == 2", tests)
        self.assertIn("GetRegionalInteriorTreasureCacheCount(\"hollow_citadel\") == 5", tests)
        self.assertIn("== 16", tests)


if __name__ == "__main__":
    unittest.main()
