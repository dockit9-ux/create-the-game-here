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


class PlayerTargetResolverTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.source = read("Assets/EchoesOfTheRift/Runtime/Player/PlayerTargetResolver.cs")

    def test_target_lookup_is_shared_and_rate_limited_globally(self):
        self.assertIn("public static class PlayerTargetResolver", self.source)
        self.assertIn("public const float LookupRetrySeconds = 0.75f", self.source)
        self.assertIn("private static Transform cachedPlayer;", self.source)
        self.assertIn("private static float nextLookupTime;", self.source)
        resolve = method_body(self.source, "public static Transform Resolve()")
        self.assertIn("Time.time < nextLookupTime", resolve)
        self.assertIn("nextLookupTime = Time.time + LookupRetrySeconds", resolve)
        self.assertEqual(resolve.count('GameObject.FindGameObjectWithTag("Player")'), 1)

    def test_cached_transform_must_remain_active(self):
        resolve = method_body(self.source, "public static Transform Resolve()")
        self.assertIn("cachedPlayer != null && cachedPlayer.gameObject.activeInHierarchy", resolve)
        self.assertIn("player != null && player.activeInHierarchy", resolve)

    def test_runtime_session_reset_clears_stale_static_references(self):
        self.assertIn("RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)", self.source)
        reset = method_body(self.source, "private static void ResetCacheForRuntimeSession()")
        self.assertIn("cachedPlayer = null", reset)
        self.assertIn("nextLookupTime = 0f", reset)

    def test_enemies_and_bosses_share_the_same_resolver_contract(self):
        enemy = read("Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs")
        boss = read("Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs")
        self.assertIn("target = PlayerTargetResolver.Resolve();", enemy)
        self.assertIn("target = PlayerTargetResolver.Resolve();", boss)
        self.assertNotIn("GameObject.FindGameObjectWithTag(\"Player\")", enemy)
        self.assertNotIn("GameObject.FindGameObjectWithTag(\"Player\")", boss)


if __name__ == "__main__":
    unittest.main()
