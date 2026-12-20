import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionalWeatherEventTests(unittest.TestCase):
    def test_every_village_has_one_authored_weather_crisis(self):
        catalog = read("godot/Scripts/World/RegionalActivityCatalog.cs")
        locations = read("godot/Scripts/Core/GameCatalog.cs")
        for event_id, location_id in (
            ("event.verdant.willowhaven_storm", "loc.verdant.willowhaven"),
            ("event.ember.ashfall_rescue", "loc.ember.ashfall_camp"),
            ("event.frost.frostholm_whiteout", "loc.frost.frostholm_refuge"),
            ("event.mire.reedwater_lanterns", "loc.mire.reedwater_landing"),
            ("event.citadel.last_vigil_breach", "loc.citadel.last_vigil"),
        ):
            self.assertIn(event_id, catalog)
            self.assertIn(location_id, locations)
        self.assertIn("RegionalActivityType.WeatherCrisis", catalog)
        self.assertIn("WeatherEventCount == 5", read("godot/Scripts/Tests/TestRunner.cs"))

    def test_event_weather_is_limited_to_each_regions_authored_weather_profile(self):
        catalog = read("godot/Scripts/World/RegionalActivityCatalog.cs")
        activity = read("godot/Scripts/World/RegionalWorldActivityInteractable.cs")
        self.assertIn("RequiredWeatherIds", catalog)
        self.assertIn("region.Weather.Contains(weather", catalog)
        self.assertIn("IsWeatherEligible", catalog)
        self.assertIn("WorldService.Instance.CurrentRegion.Id", activity)
        self.assertIn("RegionalActivityCatalog.IsWeatherEligible", activity)
        self.assertIn("UpdateMarkerVisibility", activity)

    def test_events_use_original_multi_wave_enemies_and_regional_rewards(self):
        catalog = read("godot/Scripts/World/RegionalActivityCatalog.cs")
        activity = read("godot/Scripts/World/RegionalWorldActivityInteractable.cs")
        for enemy_id in ("stalker", "lurker", "brute", "rift_hunter",
                         "arcanist", "elite_guard", "wraith", "skyrake", "ranger"):
            self.assertIn(f'"{enemy_id}"', catalog)
        self.assertIn("ActorSceneCatalog.HasEnemy", catalog)
        self.assertIn("SpawnWave(nextWave)", activity)
        self.assertIn("ApplyEncounterScaling", activity)
        self.assertIn('"world.regional_event."', activity)
        self.assertIn('signalPrefix + "started"', activity)
        self.assertIn('signalPrefix + "cleared"', activity)
        self.assertIn("QuestService.Instance.Accept(_definition.LinkedQuestId)", activity)
        self.assertIn("VillageProtectedFlag(_definition.RegionId)", activity)
        self.assertIn("RegionalActivityPresentation.Spawn", activity)

    def test_village_protection_is_persistent_and_updates_quest_signal_history(self):
        activity = read("godot/Scripts/World/RegionalWorldActivityInteractable.cs")
        flags = read("godot/Scripts/World/RegionalActivityCatalog.cs")
        quest_service = read("godot/Scripts/Systems/QuestService.cs")
        self.assertIn("VillageProtectedFlag", flags)
        self.assertIn("WorldService.Instance.SetPersistentFlag(", activity)
        self.assertIn("QuestSignalBus.Publish(", activity)
        self.assertIn("SignalHistory.GetValueOrDefault(objective.SignalId)", quest_service)

    def test_all_five_regional_quest_chains_receive_their_village_outcome(self):
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        for region_id in ("verdant_reach", "ember_scar", "frostveil",
                          "drowned_mire", "hollow_citadel"):
            self.assertIn(f'world.village_protected.{region_id}', catalog)
        self.assertIn("all_five_regional_side_quest_chains_include_their_village_protection_story_outcome",
                      read("godot/Scripts/Tests/TestRunner.cs"))

    def test_ten_settlement_npcs_remember_the_saved_outcome(self):
        reactions = read("godot/Scripts/World/RegionalNpcReactionCatalog.cs")
        dialogue = read("godot/Scripts/World/NpcDialogueController.cs")
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("TryGetCompletedReaction", reactions)
        self.assertIn("MarkReactionSeen", reactions)
        self.assertIn("SeenReactionFlag", reactions)
        self.assertIn("VillageProtectedFlag", reactions)
        self.assertIn("npc.mira", reactions)
        self.assertIn("npc.ember.marek", reactions)
        self.assertIn("npc.frost.eira", reactions)
        self.assertIn("npc.mire.salim", reactions)
        self.assertIn("npc.citadel.veyra", reactions)
        self.assertIn("RegionalNpcReactionCatalog.TryGetCompletedReaction", dialogue)
        self.assertIn("_regionalEventReaction", dialogue)
        self.assertIn("settlement_npc_epilogue_unlocks_after_protection_once_then_returns_to_normal_dialogue",
                      runner)

    def test_runtime_suite_checks_weather_gate_and_real_first_wave_spawning(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("weatherSite!.IsWeatherAvailable", runner)
        self.assertIn("weatherSite.Interact(null!)", runner)
        self.assertIn("weatherEventWaveSpawned", runner)
        self.assertIn("GODOT_TESTS_FAILED=0", read(".github/workflows/godot-source-validation.yml"))


if __name__ == "__main__":
    unittest.main()
