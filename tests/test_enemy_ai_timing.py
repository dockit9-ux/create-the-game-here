import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE_PATH = ROOT / "Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs"


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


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
        self.assertIn("float currentMoveSpeed = UsesAmbushBurst", movement)
        self.assertIn("desiredMoveDirection * currentMoveSpeed", movement)
        self.assertIn("Mathf.Max(moveSpeed, ambushBurstSpeed)", movement)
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


    def test_enemies_and_bosses_use_one_shared_rate_limited_player_resolver(self):
        think = method_body(self.source, "private void Think()")
        self.assertIn("target = PlayerTargetResolver.Resolve();", think)
        self.assertNotIn("FindGameObjectWithTag", think)

        boss = read("Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs")
        resolve_boss = method_body(boss, "private void ResolveTarget()")
        self.assertIn("target = PlayerTargetResolver.Resolve();", resolve_boss)
        self.assertNotIn("FindGameObjectWithTag", resolve_boss)

        resolver_source = read("Assets/EchoesOfTheRift/Runtime/Player/PlayerTargetResolver.cs")
        resolver = method_body(resolver_source, "public static Transform Resolve()")
        self.assertIn("private static Transform cachedPlayer;", resolver_source)
        self.assertIn("private static float nextLookupTime;", resolver_source)
        self.assertIn("LookupRetrySeconds = 0.75f", resolver_source)
        self.assertIn("Time.time < nextLookupTime", resolver)
        self.assertIn("nextLookupTime = Time.time + LookupRetrySeconds", resolver)
        self.assertIn('GameObject.FindGameObjectWithTag("Player")', resolver)
        self.assertIn("cachedPlayer.gameObject.activeInHierarchy", resolver)
        self.assertIn("player.activeInHierarchy", resolver)

        self.assertIn("RuntimeInitializeLoadType.SubsystemRegistration", resolver_source)
        self.assertIn("cachedPlayer = null;", resolver_source)
        self.assertIn("nextLookupTime = 0f;", resolver_source)

    def test_dead_or_despawned_player_targets_are_invalidated_for_shared_reacquisition(self):
        think = method_body(self.source, "private void Think()")
        self.assertIn("!target.gameObject.activeInHierarchy", think)
        self.assertIn("target = null", think)
        self.assertIn("PlayerTargetResolver.Invalidate(staleTarget)", think)
        self.assertIn("!targetHealth.IsAlive", think)

        resolver_source = read("Assets/EchoesOfTheRift/Runtime/Player/PlayerTargetResolver.cs")
        resolve = method_body(resolver_source, "public static Transform Resolve()")
        invalidate = method_body(resolver_source, "public static void Invalidate(Transform stalePlayer)")
        self.assertIn("cachedHealth != null && cachedHealth.IsAlive", resolve)
        self.assertIn("playerHealth != null && playerHealth.IsAlive", resolve)
        self.assertIn("cachedPlayer != stalePlayer", invalidate)
        self.assertIn("cachedPlayer = null", invalidate)
        self.assertIn("nextLookupTime = Time.time + LookupRetrySeconds", invalidate)

        boss = read("Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs")
        resolve_boss = method_body(boss, "private void ResolveTarget()")
        update_boss = method_body(boss, "private void Update()")
        perform = method_body(boss, "private IEnumerator PerformAttack(")
        self.assertIn("targetHealth = target.GetComponentInParent<CombatHealth>()", resolve_boss)
        self.assertIn("!targetHealth.IsAlive", resolve_boss)
        self.assertIn("PlayerTargetResolver.Invalidate(staleTarget)", resolve_boss)
        self.assertIn("targetHealth == null || !targetHealth.IsAlive", update_boss)
        self.assertIn("targetHealth == null || !targetHealth.IsAlive", perform)

    def test_heavy_enemy_telegraph_uses_a_snapshot_and_misses_after_a_dodge(selfelf):

        think = method_body(self.source, "private void Think()")
        resolve = method_body(self.source, "private void ResolveTelegraphedAttack()")
        self.assertIn("pendingAttackPoint = targetHealth.transform.position;", think)
        self.assertIn("Vector3 telegraphedPoint = pendingAttackPoint;", resolve)
        self.assertIn("victim.transform.position - telegraphedPoint", resolve)
        self.assertIn("float warnedAreaRadius = Mathf.Max(0.75f, attackRange * 0.55f)", resolve)
        self.assertIn("warnedAreaOffset.sqrMagnitude > warnedAreaRadius * warnedAreaRadius", resolve)
        self.assertLess(
            resolve.index("warnedAreaOffset.sqrMagnitude > warnedAreaRadius * warnedAreaRadius"),
            resolve.index("DealMeleeDamage(victim")
        )
        stagger = method_body(self.source, "public void ApplyStagger(float duration)")
        self.assertIn("pendingAttackPoint = Vector3.zero", stagger)
        set_target = method_body(self.source, "public void SetTarget(Transform newTarget)")
        self.assertIn("pendingTelegraphedAttack = false", set_target)
        self.assertIn("pendingAttackTarget = null", set_target)
        self.assertIn("pendingAttackPoint = Vector3.zero", set_target)

    def test_obstacle_avoidance_uses_allocation_free_scored_spherecast_probes(self):
        avoidance = method_body(self.source, "private Vector3 ApplyObstacleAvoidance(")
        self.assertIn("Physics.SphereCast(", avoidance)
        self.assertIn("obstacleProbeRadius", avoidance)
        self.assertIn("obstacleLayers", avoidance)
        self.assertIn("for (int index = 1; index < AvoidanceAngles.Length; index++)", avoidance)
        self.assertIn("float forwardProgress = Vector3.Dot(candidate, direction)", avoidance)
        self.assertIn("Vector3.Dot(candidate, lastAvoidanceDirection)", avoidance)
        self.assertIn("bestClearScore", avoidance)
        self.assertIn("bestFallbackClearance", avoidance)
        self.assertIn("lastAvoidanceDirection", avoidance)
        self.assertIn("avoidanceDirectionUntil = Time.time + 0.75f", avoidance)

    def test_obstacle_filter_ignores_self_hierarchy_and_other_combatants(self):
        blocker = method_body(self.source, "private bool IsBlockingObstacle(Collider candidate)")
        self.assertIn("candidateTransform == transform", blocker)
        self.assertIn("candidateTransform.IsChildOf(transform)", blocker)
        self.assertIn("transform.IsChildOf(candidateTransform)", blocker)
        self.assertIn("candidate.GetComponentInParent<CombatHealth>() == null", blocker)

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
