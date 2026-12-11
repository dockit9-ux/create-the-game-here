import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class RuntimePoolingTests(unittest.TestCase):
    def test_pool_is_persistent_prefab_keyed_and_has_a_retention_cap(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Pooling/RuntimeObjectPool.cs").read_text(encoding="utf-8")
        self.assertIn("RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)", source)
        self.assertIn("DontDestroyOnLoad(root)", source)
        self.assertIn("Dictionary<GameObject, Queue<GameObject>>", source)
        self.assertIn("MaximumRetainedPerPrefab = 16", source)
        self.assertIn("public static GameObject Spawn(", source)
        self.assertIn("public static void Release(", source)

    def test_pool_resets_particle_audio_and_reuses_lease_safely(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Pooling/RuntimeObjectPool.cs").read_text(encoding="utf-8")
        self.assertIn("StopEmittingAndClear", source)
        self.assertIn("audioSources[index].Stop()", source)
        self.assertIn("GetLeaseId(item) == lease", source)
        self.assertIn("WaitForSeconds(delaySeconds)", source)
        self.assertIn("item.SetActive(false)", source)
        self.assertIn("item.SetActive(true)", source)

    def test_ability_effects_and_prefab_projectiles_use_the_pool(self):
        caster = (ROOT / "Assets/EchoesOfTheRift/Runtime/Abilities/PlayerAbilityCaster.cs").read_text(encoding="utf-8")
        self.assertIn("RuntimeObjectPool.Spawn(ability.EffectPrefab", caster)
        self.assertIn("RuntimeObjectPool.ReleaseAfter(effect, ability.EffectLifetime)", caster)
        self.assertIn("RuntimeObjectPool.Spawn(ability.EffectPrefab", caster)

    def test_bow_visual_prefabs_use_the_pool_with_a_safe_placeholder_fallback(self):
        combat = (ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs").read_text(encoding="utf-8")
        self.assertIn("RuntimeObjectPool.Spawn(bowProjectileVisualPrefab, spawnPosition, rotation)", combat)
        self.assertIn("CreateBowArrowPlaceholder(spawnPosition, rotation)", combat)

    def test_projectile_release_paths_return_to_pool_and_reset_runtime_state(self):
        projectile = (ROOT / "Assets/EchoesOfTheRift/Runtime/Abilities/RiftAbilityProjectile.cs").read_text(encoding="utf-8")
        self.assertIn("RuntimeObjectPool.Release(gameObject)", projectile)
        self.assertNotIn("Destroy(gameObject)", projectile)
        self.assertIn("hitTargets.Clear()", projectile)
        self.assertIn("collisionRadius = prefabCollisionRadius", projectile)
        boss_projectile = (ROOT / "Assets/EchoesOfTheRift/Runtime/Bosses/BossRiftProjectile.cs").read_text(encoding="utf-8")
        self.assertIn("RuntimeObjectPool.Release(gameObject)", boss_projectile)
        self.assertNotIn("Destroy(gameObject)", boss_projectile)

    def test_procedural_fallback_objects_are_not_falsely_treated_as_pooled(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Pooling/RuntimeObjectPool.cs").read_text(encoding="utf-8")
        self.assertIn("if (!prefabByInstance.TryGetValue", source)
        self.assertIn("Destroy(item)", source)


    def test_primitive_templates_are_cached_and_reused_by_type(self):
        source = (ROOT / "Assets/EchoesOfTheRift/Runtime/Pooling/RuntimeObjectPool.cs").read_text(encoding="utf-8")
        self.assertIn("Dictionary<PrimitiveType, GameObject> primitiveTemplates", source)
        self.assertIn("GetPrimitiveTemplate(PrimitiveType primitiveType)", source)
        self.assertIn("GameObject.CreatePrimitive(primitiveType)", source)
        self.assertIn("SpawnPrimitive(", source)
        self.assertIn("instanceToSpawn.transform.localScale = localScale", source)

    def test_enemy_and_boss_projectile_and_telegraph_paths_use_the_pool(self):
        enemy = (ROOT / "Assets/EchoesOfTheRift/Runtime/AI/EnemyBrain.cs").read_text(encoding="utf-8")
        boss = (ROOT / "Assets/EchoesOfTheRift/Runtime/Bosses/BossBrain.cs").read_text(encoding="utf-8")
        boss_projectile = (ROOT / "Assets/EchoesOfTheRift/Runtime/Bosses/BossRiftProjectile.cs").read_text(encoding="utf-8")
        self.assertIn("RuntimeObjectPool.Spawn(projectileVisualPrefab", enemy)
        self.assertIn("RuntimeObjectPool.SpawnPrimitive(", enemy)
        self.assertIn("RuntimeObjectPool.SpawnPrimitive(", boss)
        self.assertIn("projectile.GetComponent<BossRiftProjectile>()", boss)
        self.assertIn("if (flight == null)", boss)
        self.assertNotIn("projectile.AddComponent<BossRiftProjectile>().Configure", boss)
        self.assertIn("RuntimeObjectPool.Release(telegraph)", boss)
        self.assertIn("RuntimeObjectPool.Release(activeTelegraph)", boss)
        self.assertIn("RuntimeObjectPool.Release(gameObject)", boss_projectile)

    def test_boss_projectile_component_is_reused_on_a_pooled_primitive(self):
        playmode = (ROOT / "Assets/EchoesOfTheRift/Tests/PlayMode/RuntimeObjectPoolPlayModeTests.cs").read_text(encoding="utf-8")
        self.assertIn("ReusedPrimitive_ReusesItsBossProjectileComponent", playmode)
        self.assertIn("Assert.AreSame(original, reused.GetComponent<BossRiftProjectile>())", playmode)
        self.assertIn("Assert.AreEqual(1, reused.GetComponents<BossRiftProjectile>().Length)", playmode)

    def test_ability_primitive_fallback_uses_the_primitive_pool(self):
        caster = (ROOT / "Assets/EchoesOfTheRift/Runtime/Abilities/PlayerAbilityCaster.cs").read_text(encoding="utf-8")
        self.assertIn("RuntimeObjectPool.SpawnPrimitive(", caster)


if __name__ == "__main__":
    unittest.main()
