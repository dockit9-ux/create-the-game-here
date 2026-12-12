import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE_PATH = ROOT / "Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs"


def method_body(source: str, signature: str) -> str:
    start = source.find(signature)
    if start < 0:
        raise AssertionError(f"Missing method: {signature}")
    opening = source.find("{", start)
    if opening < 0:
        raise AssertionError(f"Missing method body: {signature}")

    depth = 0
    for index in range(opening, len(source)):
        if source[index] == "{":
            depth += 1
        elif source[index] == "}":
            depth -= 1
            if depth == 0:
                return source[opening + 1:index]
    raise AssertionError(f"Unbalanced method body: {signature}")


class EnemyLineOfSightTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.source = SOURCE_PATH.read_text(encoding="utf-8")

    def test_melee_damage_requires_forward_arc_and_clear_visibility(self):
        attack = method_body(self.source, "private void DealMeleeDamage(")
        self.assertIn("IsWithinMeleeArc(victim)", attack)
        self.assertIn("HasClearLineOfSight(victim)", attack)

    def test_melee_enemy_approaches_when_obstacle_blocks_target(self):
        think = method_body(self.source, "private void Think()")
        self.assertIn("!HasClearLineOfSight(targetHealth)", think)
        self.assertIn("ApplyObstacleAvoidance(moveDirection)", think)

    def test_ranged_enemy_repositions_instead_of_firing_through_obstacles(self):
        ranged = method_body(self.source, "private void ThinkRanged(")
        self.assertIn("!HasClearLineOfSight(targetHealth)", ranged)
        self.assertIn("ApplyObstacleAvoidance(seekDirection.normalized)", ranged)

    def test_visibility_ray_requires_the_first_hit_to_belong_to_target(self):
        visibility = method_body(self.source, "private bool HasClearLineOfSight(")
        self.assertIn("Physics.Raycast(", visibility)
        self.assertIn("lineOfSightLayers", visibility)
        self.assertIn("QueryTriggerInteraction.Ignore", visibility)
        self.assertIn("GetComponentInParent<CombatHealth>() == victim", visibility)

    def test_obstacle_avoidance_uses_its_own_mask_and_scored_candidates(self):
        avoidance = method_body(self.source, "private Vector3 ApplyObstacleAvoidance(")
        self.assertIn("obstacleLayers", avoidance)
        self.assertIn("obstacleProbeRadius", avoidance)
        self.assertIn("AvoidanceAngles", avoidance)
        self.assertIn("bestClearScore", avoidance)
        self.assertIn("bestFallbackClearance", avoidance)
        self.assertIn("lastAvoidanceDirection", avoidance)
        self.assertIn("IsBlockingObstacle(candidateHit.collider)", avoidance)
        self.assertNotIn("targetLayers", avoidance)

        blocker = method_body(self.source, "private bool IsBlockingObstacle(")
        self.assertIn("candidateTransform.IsChildOf(transform)", blocker)
        self.assertIn("GetComponentInParent<CombatHealth>() == null", blocker)

    def test_ranged_retreat_and_strafing_respect_obstacles(self):
        ranged = method_body(self.source, "private void ThinkRanged(")
        self.assertIn("ApplyObstacleAvoidance(retreat.normalized)", ranged)
        self.assertIn("ApplyObstacleAvoidance(-transform.forward)", ranged)
        self.assertIn("ApplyObstacleAvoidance(strafe.normalized)", ranged)

    def test_projectile_spawn_rechecks_visibility(self):
        projectile = method_body(self.source, "private void LaunchRangedProjectile(")
        self.assertIn("!HasClearLineOfSight(victim)", projectile)
        visibility_check = projectile.find("HasClearLineOfSight(victim)")
        spawn_positions = [
            position for position in (
                projectile.find("Instantiate("),
                projectile.find("RuntimeObjectPool.Spawn("),
                projectile.find("CreateProjectilePlaceholder(")
            ) if position >= 0
        ]
        self.assertTrue(spawn_positions, "Ranged attack must use a projectile spawn path.")
        self.assertLess(visibility_check, min(spawn_positions))


if __name__ == "__main__":
    unittest.main()
