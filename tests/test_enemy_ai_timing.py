import re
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


class EnemyAITimingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.source = SOURCE_PATH.read_text(encoding="utf-8")

    def test_decision_interval_only_throttles_think(self):
        update = method_body(self.source, "private void Update()")
        think_call = update.find("Think();")
        movement_call = update.find("ApplyMovement();", think_call)
        self.assertGreaterEqual(think_call, 0)
        self.assertGreater(movement_call, think_call)
        self.assertIn("if (Time.time >= nextThinkTime)", update)
        self.assertNotIn("ApplyMovement();", update[update.find("if (Time.time >= nextThinkTime)"):movement_call])

    def test_planar_motion_uses_frame_delta_time(self):
        movement = method_body(self.source, "private void ApplyMovement()")
        self.assertIn("desiredMoveDirection * moveSpeed", movement)
        self.assertIn("controller.Move(velocity * Time.deltaTime)", movement)
        self.assertIn("transform.position += planarVelocity * Time.deltaTime", movement)

    def test_turning_uses_frame_delta_time_outside_think_method(self):
        update = method_body(self.source, "private void Update()")
        think = method_body(self.source, "private void Think()")
        self.assertIn("turnSpeed * Time.deltaTime", update)
        self.assertNotIn("turnSpeed * Time.deltaTime", think)

    def test_character_controller_enemies_receive_gravity(self):
        movement = method_body(self.source, "private void ApplyMovement()")
        self.assertIn("controller.isGrounded", movement)
        self.assertIn("verticalVelocity += gravity * Time.deltaTime", movement)
        self.assertIn("Vector3.up * verticalVelocity", movement)

    def test_disengage_and_stagger_stop_horizontal_pursuit(self):
        update = method_body(self.source, "private void Update()")
        think = method_body(self.source, "private void Think()")
        self.assertIn("desiredMoveDirection = Vector3.zero", update)
        self.assertIn("float disengageSquared = disengageRange * disengageRange;", think)
        self.assertIn("if (distanceSquared > disengageSquared)", think)
        self.assertIn("UpdateIdleBehaviour();", think)
        idle = method_body(self.source, "private void UpdateIdleBehaviour()")
        self.assertIn("StopPursuit();", idle)
        self.assertIn("UpdateIdleBehaviour();", think)
        idle = method_body(self.source, "private void UpdateIdleBehaviour()")
        self.assertIn("if (IsRoaming)", idle)
        self.assertIn("UpdateRoaming();", idle)
        self.assertIn("desiredMoveDirection = Vector3.zero", think)

        stagger = method_body(self.source, "public void ApplyStagger(float duration)")
        self.assertIn("desiredMoveDirection = Vector3.zero", stagger)
        self.assertIn("pendingTelegraphedAttack = false", stagger)


    def test_enemies_share_a_rate_limited_player_tag_lookup(self):
        think = method_body(self.source, "private void Think()")
        resolver = method_body(self.source, "private Transform ResolveSharedPlayerTarget()")

        self.assertIn("target = ResolveSharedPlayerTarget();", think)
        self.assertNotIn("FindGameObjectWithTag", think)
        self.assertIn("private static Transform cachedPlayerTarget;", self.source)
        self.assertIn("private static float nextPlayerTargetLookupTime;", self.source)
        self.assertIn("private const float PlayerTargetLookupRetrySeconds = 0.75f;", self.source)
        self.assertIn("Time.time < nextPlayerTargetLookupTime", resolver)
        self.assertIn("nextPlayerTargetLookupTime = Time.time + PlayerTargetLookupRetrySeconds", resolver)
        self.assertIn('GameObject.FindGameObjectWithTag("Player")', resolver)
        self.assertIn("cachedPlayerTarget.gameObject.activeInHierarchy", resolver)
        self.assertIn("player.activeInHierarchy", resolver)

    def test_think_cadence_scales_with_target_distance(self):
        think = method_body(self.source, "private void Think()")
        cadence = method_body(self.source, "private float GetThinkInterval(float distanceSquared)")
        self.assertIn("GetThinkInterval(distanceSquared)", think)
        self.assertIn("mediumThinkDistance", cadence)
        self.assertIn("farThinkDistance", cadence)
        self.assertIn("mediumThinkInterval", cadence)
        self.assertIn("farThinkInterval", cadence)
        self.assertIn("lostTargetRetryInterval", think)


if __name__ == "__main__":
    unittest.main()
