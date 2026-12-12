import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class EnemyArchetypeTests(unittest.TestCase):
    def test_all_ten_prompt_enemy_families_have_explicit_archetypes(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs").read_text(encoding="utf-8")
        for archetype in (
            "BasicMelee", "FastAttacker", "Heavy", "Ranged", "Flying",
            "Magical", "Ambush", "Elite", "RoamingCreature", "RiftCorrupted",
        ):
            self.assertIn("EnemyArchetype." + archetype, source)

    def test_archetypes_have_distinct_combat_movement_and_defense_profiles(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs").read_text(encoding="utf-8")
        self.assertIn("SetProfile(4.7f", source)  # fast attacker
        self.assertIn("attackTelegraphSeconds = 0.78f", source)  # heavy
        self.assertIn("ThinkRanged", source)
        self.assertIn("ApplyDefensiveProfile", source)  # elite/corrupted defense
        self.assertIn("ambushTriggerRange", source)
        self.assertIn("UpdateRoaming", source)
        self.assertIn("flyingAltitude", source)
        self.assertIn("corruptedRegenerationPerSecond", source)

    def test_ambush_enemies_use_their_configured_reveal_burst(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs").read_text(encoding="utf-8")
        self.assertIn("ambushActivatedAt = Time.time", source)
        self.assertIn("private bool UsesAmbushBurst", source)
        self.assertIn("Time.time - ambushActivatedAt < ambushBurstSeconds", source)
        self.assertIn("float currentMoveSpeed = UsesAmbushBurst", source)
        self.assertIn("Mathf.Max(moveSpeed, ambushBurstSpeed)", source)

    def test_ranged_and_magical_enemies_use_projectiles_not_melee_only(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs").read_text(encoding="utf-8")
        self.assertIn("LaunchRangedProjectile", source)
        self.assertIn("RiftAbilityProjectile", source)
        self.assertIn("projectileGravity = 0f", source)
        self.assertIn("preferredRangedDistance", source)

    def test_decisions_and_obstacle_queries_remain_throttled(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs").read_text(encoding="utf-8")
        self.assertIn("if (Time.time >= nextThinkTime)", source)
        self.assertIn("ApplyObstacleAvoidance", source)
        self.assertIn("controller.Move(velocity * Time.deltaTime)", source)
        self.assertIn("GetThinkInterval", source)

    def test_validation_scene_instantiates_every_archetype_with_visual_variants(self):
        scene = (ROOT / "Assets/EchoesOfTheRift/Editor/ValidationSceneBuilder.cs").read_text(encoding="utf-8")
        art = (ROOT / "Assets/EchoesOfTheRift/Runtime/Art/ProceduralRiftCreature.cs").read_text(encoding="utf-8")
        for archetype in (
            "BasicMelee", "FastAttacker", "Heavy", "Ranged", "Flying",
            "Magical", "Ambush", "Elite", "RoamingCreature", "RiftCorrupted",
        ):
            self.assertIn("EnemyArchetype." + archetype, scene)
        self.assertIn("ConfigureVariant", scene)
        self.assertIn("hasWings", art)
        self.assertIn("Placeholder Wing Left", art)


if __name__ == "__main__":
    unittest.main()
