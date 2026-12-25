from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]


class DailyNpcLifeSourceContracts(unittest.TestCase):
    def read(self, relative: str) -> str:
        return (ROOT / relative).read_text(encoding="utf-8")

    def test_villager_schedule_has_four_world_time_phases_and_dedicated_routes(self):
        routine = self.read("godot/Scripts/World/AmbientVillagerWanderBehaviour.cs")
        for required in (
            "AmbientRoutinePhase.Morning",
            "AmbientRoutinePhase.Work",
            "AmbientRoutinePhase.Evening",
            "AmbientRoutinePhase.Night",
            "ResolvePhaseForHour",
            "WorkWaypoints",
            "EveningWaypoints",
            "NightWaypoints",
            "HasCompleteDailySchedule",
            "_npc?.SetAmbientWorkAnimation(working)",
            "SetWorking(true)",
        ):
            self.assertIn(required, routine)

    def test_npc_dialogue_controller_drives_original_work_clip(self):
        npc = self.read("godot/Scripts/World/NpcDialogueController.cs")
        self.assertIn('HasClip("Work")', npc)
        self.assertIn("SetAmbientWorkAnimation(bool working)", npc)
        self.assertIn('_actorVisual.Play(clip, restart: false)', npc)

    def test_profession_role_selects_a_separate_work_route_in_every_region(self):
        composer = self.read("godot/Scripts/World/RegionPopulationComposer.cs")
        self.assertIn("GameCatalog.NpcById.TryGetValue", composer)
        self.assertIn("ResolveWorkOffset(npcRole, routePhase)", composer)
        self.assertIn("workRoute:", composer)
        self.assertIn("eveningRoute:", composer)
        for role in ("blacksmith", "potter", "gatherer", "hunter", "cartographer",
                     "watcher", "ferryman", "lantern_keeper", "trader"):
            self.assertIn(role, composer)

    def test_merchants_use_role_and_world_clock_for_original_ambient_clips(self):
        shop = self.read("godot/Scripts/World/ShopkeeperInteractable.cs")
        for required in (
            "ResolveDailyRoutineClip",
            "WorldService.Instance.WorldTimeHours",
            '"Restock"',
            '"Work"',
            '"Present_Goods"',
            'SetAmbientRoutineClip("Trade"',
            "HasActiveAmbientRoutineClip",
        ):
            self.assertIn(required, shop)

    def test_original_blender_actor_generator_contains_work_and_merchant_routine_clips(self):
        generator = self.read("Tools/Blender/generate_actor_expansions.py")
        for clip in ('"Work"', '"Present_Goods"', '"Restock"'):
            self.assertIn(clip, generator)


if __name__ == "__main__":
    unittest.main()
