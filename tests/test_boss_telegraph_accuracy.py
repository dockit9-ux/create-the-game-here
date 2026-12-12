import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def method_body(source: str, signature: str) -> str:
    start = source.find(signature)
    if start < 0:
        raise AssertionError(f"Missing method: {signature}")
    opening = source.find("{", start)
    if opening < 0:
        raise AssertionError(f"Missing body: {signature}")
    depth = 0
    for index in range(opening, len(source)):
        if source[index] == "{":
            depth += 1
        elif source[index] == "}":
            depth -= 1
            if depth == 0:
                return source[opening + 1:index]
    raise AssertionError(f"Unbalanced body: {signature}")


class BossTelegraphAccuracyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.source = read("Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs")

    def test_attack_execution_receives_the_same_position_used_to_draw_telegraph(self):
        perform = method_body(self.source, "private IEnumerator PerformAttack(")
        self.assertIn("Vector3 targetPoint = target != null ? target.position", perform)
        self.assertIn("telegraphPosition = attack.Style == BossAttackStyle.GroundShockwave", perform)
        self.assertIn("ExecuteMelee(attack, multiplier, targetPoint)", perform)
        self.assertIn("ExecuteProjectile(attack, multiplier, targetPoint)", perform)

    def test_melee_sweep_misses_if_player_leaves_the_warned_area(self):
        melee_signature = (
            "private void ExecuteMelee(BossAttackPatternDefinition attack, float multiplier,\n"
            "            Vector3 telegraphedTargetPoint)"
        )
        self.assertIn(melee_signature, self.source)
        melee = method_body(
            self.source,
            "private void ExecuteMelee(BossAttackPatternDefinition attack, float multiplier,"
        )
        self.assertIn("target.position - telegraphedTargetPoint", melee)
        self.assertIn("float telegraphRadius = attack.Radius + 0.5f", melee)
        self.assertIn("targetOffsetFromTelegraph.sqrMagnitude > telegraphRadius * telegraphRadius", melee)
        self.assertIn("attack.MinimumRange", melee)
        self.assertIn("attack.MaximumRange", melee)
        self.assertIn("Vector3.Dot(transform.forward, delta.normalized)", melee)

    def test_boss_projectile_aims_at_the_warned_point_not_a_moving_live_target(self):
        projectile_signature = (
            "private void ExecuteProjectile(BossAttackPatternDefinition attack, float multiplier,\n"
            "            Vector3 telegraphedTargetPoint)"
        )
        self.assertIn(projectile_signature, self.source)
        projectile = method_body(
            self.source,
            "private void ExecuteProjectile(BossAttackPatternDefinition attack, float multiplier,"
        )
        self.assertIn("Vector3 aimPoint = telegraphedTargetPoint + Vector3.up", projectile)
        self.assertIn("Vector3 direction = aimPoint - origin.position", projectile)
        self.assertNotIn("target.position", projectile)

    def test_boss_prefers_an_alternative_valid_attack_but_keeps_single_pattern_fallback(self):
        choose = method_body(self.source, "private BossAttackPatternDefinition ChooseAttack(float distance)")
        update = method_body(self.source, "private void Update()")
        self.assertIn("BossAttackPatternDefinition repeatedFallback = null", choose)
        self.assertIn("candidate.AttackId != lastAttackId", choose)
        self.assertIn("if (repeatedFallback == null)", choose)
        self.assertIn("return repeatedFallback", choose)
        self.assertIn("lastAttackId = attack.AttackId", update)
        self.assertLess(update.index("lastAttackId = attack.AttackId"),
                        update.index("StartCoroutine(PerformAttack(attack))"))

    def test_shockwave_keeps_its_boss_centered_warning_and_damage_origin(self):
        perform = method_body(self.source, "private IEnumerator PerformAttack(")
        shockwave = method_body(
            self.source,
            "private void ExecuteShockwave(BossAttackPatternDefinition attack, float multiplier)"
        )
        self.assertIn("attack.Style == BossAttackStyle.GroundShockwave\n                ? transform.position : targetPoint", perform)
        self.assertIn("Vector3 center = transform.position", shockwave)


if __name__ == "__main__":
    unittest.main()
