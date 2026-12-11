using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoesOfTheRift.Pooling;
using EchoesOfTheRift.Bosses;

namespace EchoesOfTheRift.Tests.PlayMode
{
    public sealed class RuntimeObjectPoolPlayModeTests
    {
        [UnityTest]
        public IEnumerator SpawnReleaseAndSpawn_ReusesTheSamePooledInstance()
        {
            GameObject first = RuntimeObjectPool.SpawnPrimitive(
                PrimitiveType.Capsule,
                Vector3.zero,
                Quaternion.identity,
                Vector3.one);

            Assert.IsNotNull(first);
            Assert.IsTrue(first.activeInHierarchy);

            RuntimeObjectPool.Release(first);
            yield return null;

            Vector3 expectedPosition = new Vector3(3f, 2f, -1f);
            Vector3 expectedScale = Vector3.one * 0.5f;
            GameObject second = RuntimeObjectPool.SpawnPrimitive(
                PrimitiveType.Capsule,
                expectedPosition,
                Quaternion.identity,
                expectedScale);

            Assert.AreSame(first, second);
            Assert.IsTrue(second.activeInHierarchy);
            Assert.AreEqual(expectedPosition, second.transform.position);
            Assert.AreEqual(expectedScale, second.transform.localScale);

            RuntimeObjectPool.Release(second);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReusedPrimitive_ReusesItsBossProjectileComponent()
        {
            GameObject first = RuntimeObjectPool.SpawnPrimitive(
                PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, Vector3.one * 0.55f);
            BossRiftProjectile original = first.GetComponent<BossRiftProjectile>();
            if (original == null)
                original = first.AddComponent<BossRiftProjectile>();

            RuntimeObjectPool.Release(first);
            yield return null;

            GameObject reused = RuntimeObjectPool.SpawnPrimitive(
                PrimitiveType.Sphere, Vector3.forward * 4f, Quaternion.identity, Vector3.one * 0.55f);

            Assert.AreSame(first, reused);
            Assert.AreSame(original, reused.GetComponent<BossRiftProjectile>());
            Assert.AreEqual(1, reused.GetComponents<BossRiftProjectile>().Length);

            RuntimeObjectPool.Release(reused);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DelayedRelease_FromAnOldLeaseDoesNotReleaseAReusedInstance()
        {
            GameObject first = RuntimeObjectPool.SpawnPrimitive(
                PrimitiveType.Capsule,
                Vector3.zero,
                Quaternion.identity,
                Vector3.one);

            RuntimeObjectPool.ReleaseAfter(first, 0f);
            RuntimeObjectPool.Release(first);

            GameObject reused = RuntimeObjectPool.SpawnPrimitive(
                PrimitiveType.Capsule,
                Vector3.right,
                Quaternion.identity,
                Vector3.one);

            Assert.AreSame(first, reused);
            Assert.IsTrue(reused.activeInHierarchy);

            // The delayed release started for the previous lease resumes after this frame.
            yield return null;

            Assert.IsTrue(
                reused.activeInHierarchy,
                "A delayed return from an earlier lease must not deactivate a reused object.");

            RuntimeObjectPool.Release(reused);
            yield return null;
        }
    }
}
