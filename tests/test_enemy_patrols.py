import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class EnemyPatrolTests(unittest.TestCase):
    def test_enemy_brain_copies_and_cycles_world_space_routes(self):
        source = read("Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs")
        self.assertIn("public void ConfigurePatrol(Vector3[] route)", source)
        self.assertIn("patrolWaypoints = new Vector3[route.Length]", source)
        self.assertIn("(patrolWaypointIndex + 1) % patrolWaypoints.Length", source)
        self.assertIn("public bool HasPatrolRoute", source)

    def test_unaggroed_enemies_patrol_and_pause_at_waypoints(self):
        source = read("Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs")
        self.assertIn("private void UpdateIdleBehaviour()", source)
        self.assertIn("if (HasPatrolRoute)", source)
        self.assertIn("UpdatePatrol()", source)
        self.assertIn("nextPatrolMoveTime = Time.time + patrolPauseSeconds", source)
        self.assertIn("ApplyObstacleAvoidance(direction.normalized)", source)

    def test_patrol_decisions_remain_inside_throttled_ai_think(self):
        source = read("Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs")
        update_start = source.index("private void Update()")
        think_start = source.index("private void Think()")
        update_body = source[update_start:think_start]
        self.assertIn("if (Time.time >= nextThinkTime)", update_body)
        self.assertIn("Think()", update_body)
        think_end = source.index("private void ThinkRanged(")
        think = source[think_start:think_end]
        self.assertIn("UpdateIdleBehaviour()", think)
        self.assertIn("UpdateIdleBehaviour();", think)

    def test_regional_enemies_get_routes_but_ambush_profiles_stay_hidden(self):
        builder = read("Assets/EchoesOfTheRift/Editor/RegionGrayboxSceneBuilder.cs")
        self.assertIn("brain.ConfigurePatrol(new[]", builder)
        self.assertIn("archetype != EnemyArchetype.Ambush", builder)
        self.assertIn("EnemyArchetype.Ambush", builder)


if __name__ == "__main__":
    unittest.main()
