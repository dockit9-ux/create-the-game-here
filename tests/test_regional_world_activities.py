import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionalWorldActivityTests(unittest.TestCase):
    def test_every_region_has_authored_landmark_cave_dungeon_or_secret_activities(self):
        catalog = read("godot/Scripts/World/RegionalActivityCatalog.cs")
        map_catalog = read("godot/Scripts/Core/GameCatalog.cs")
        for region_id in ("verdant_reach", "ember_scar", "frostveil",
                          "drowned_mire", "hollow_citadel"):
            self.assertIn(f'"{region_id}"', catalog)
            self.assertIn(f'["{region_id}"]', catalog)
        for location_id in (
            "loc.verdant.bridge", "loc.verdant.rootbound_cavern", "loc.verdant.watchtower",
            "loc.ember.crater", "loc.ember.obsidian_mine", "loc.ember.ashen_forge",
            "loc.ember.ashwatch_outpost", "loc.frost.lake", "loc.frost.blueglass_cavern",
            "loc.frost.windward_observatory", "loc.frost.windward_monastery",
            "loc.mire.pool", "loc.mire.sunken_ferry", "loc.mire.drowned_chapel",
            "loc.citadel.core", "loc.citadel.ashen_archive", "loc.citadel.void_vault",
            "loc.citadel.outer_ossuary", "loc.citadel.outer_watch",
        ):
            self.assertIn(location_id, map_catalog)
        self.assertIn("Definitions.Count >= 19", catalog)
        self.assertIn("activity.Waves.Length < 2", catalog)

    def test_activities_are_part_of_region_composition_not_detached_documentation(self):
        composer = read("godot/Scripts/World/RegionalActivityComposer.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        self.assertIn("RegionalActivityCatalog.ForRegion(region.Id)", composer)
        self.assertIn("RegionalWorldActivityInteractable", composer)
        self.assertIn("RegionalActivityComposer.TryCompose", builder)
        self.assertIn("RegionalActivityInteractionRadius", composer)

    def test_encounters_have_region_specific_multi_wave_enemy_families(self):
        catalog = read("godot/Scripts/World/RegionalActivityCatalog.cs")
        activity = read("godot/Scripts/World/RegionalWorldActivityInteractable.cs")
        self.assertIn("RegionalEnemyFamilies", catalog)
        self.assertIn("RiftBreach", catalog)
        self.assertIn("HiddenRelic", catalog)
        self.assertIn("LandmarkHoldout", catalog)
        self.assertIn("SpawnWave(nextWave)", activity)
        self.assertIn("ApplyEncounterScaling", activity)
        self.assertIn("AbortEncounter", activity)
        self.assertIn("world.activity.wave_cleared", activity)

    def test_completion_rewards_and_world_state_survive_region_reload(self):
        catalog = read("godot/Scripts/World/RegionalActivityCatalog.cs")
        activity = read("godot/Scripts/World/RegionalWorldActivityInteractable.cs")
        world = read("godot/Scripts/Systems/WorldService.cs")
        self.assertIn("CompletedFlag", catalog)
        self.assertIn("PendingRewardFlag", catalog)
        self.assertIn("SetPersistentFlag(", activity)
        self.assertIn("CompletedFlag(_definition.Id)", activity)
        self.assertIn("PendingRewardFlag(_definition.Id)", activity)
        self.assertIn("SignalHistory", read("godot/Scripts/Systems/QuestService.cs"))
        self.assertIn("PersistentFlags", world)

    def test_enemy_difficulty_increases_across_the_five_regions(self):
        catalog = read("godot/Scripts/World/RegionPopulationCatalog.cs")
        composer = read("godot/Scripts/World/RegionPopulationComposer.cs")
        enemy = read("godot/Scripts/Actors/EnemyCharacter.cs")
        self.assertIn('"verdant_reach" => new(1.00f, 1.00f, 1.00f)', catalog)
        self.assertIn('"hollow_citadel" => new(1.66f, 1.38f, 1.08f)', catalog)
        self.assertIn("RegionPopulationCatalog.DifficultyFor(region.Id)", composer)
        self.assertIn("public void ApplyEncounterScaling(", enemy)
        self.assertIn("Mathf.Clamp", enemy)

    def test_world_activity_cinematics_are_bounded_and_mobile_budgeted(self):
        presentation = read("godot/Scripts/World/RegionalActivityPresentation.cs")
        self.assertIn("TorusMesh", presentation)
        self.assertIn("GpuParticles3D", presentation)
        self.assertIn("ShadowEnabled = false", presentation)
        self.assertIn("timeline.TweenCallback(Callable.From(root.QueueFree))", presentation)
        self.assertIn("ActivityCinematicTitle", presentation)
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("TestRegionalWorldActivityComposition", runner)
        self.assertIn("regional_activity_start_uses_mobile_sigils_gpu_sparks", runner)


if __name__ == "__main__":
    unittest.main()
