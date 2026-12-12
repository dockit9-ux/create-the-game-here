using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Player;

namespace EchoesOfTheRift.Tests.PlayMode
{
    public sealed class PlayerCombatHitWindowPlayModeTests
    {
        private const int TargetLayer = 8;

        private GameObject playerObject;
        private GameObject targetObject;
        private WeaponDefinition weapon;
        private PlayerCombatController combat;
        private CombatHealth targetHealth;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;

            playerObject = new GameObject("Hit Window Test Player");
            CombatHealth playerHealth = playerObject.AddComponent<CombatHealth>();
            combat = playerObject.AddComponent<PlayerCombatController>();

            weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
            weapon.Configure(
                "test.single_sword",
                WeaponCategory.SingleSword,
                10f,
                20f,
                0.65f,
                1f,
                0f);

            combat.Configure(null, weapon, playerHealth, null, null, null);
            SetPrivateField(combat, "targetLayers", (LayerMask)(1 << TargetLayer));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;

            if (playerObject != null) Object.Destroy(playerObject);
            if (targetObject != null) Object.Destroy(targetObject);
            if (weapon != null) Object.Destroy(weapon);

            yield return null;
        }

        [UnityTest]
        public IEnumerator ActiveWindow_DetectsTargetEnteringTheHitVolumeAfterWindup()
        {
            CreateTarget(new Vector3(0f, 0f, 4f), false);
            Physics.SyncTransforms();

            StartAttackWindow(0.18f);
            yield return new WaitForSeconds(0.05f);

            Assert.AreEqual(100f, targetHealth.CurrentHealth,
                "The target starts outside the active attack volume.");

            targetObject.transform.position = new Vector3(0f, 0f, 1f);
            Physics.SyncTransforms();

            yield return new WaitForSeconds(0.20f);

            Assert.AreEqual(90f, targetHealth.CurrentHealth, 0.01f,
                "A target that enters the volume while the swing is active should be hit.");
        }

        [UnityTest]
        public IEnumerator ActiveWindow_DeduplicatesMultipleCollidersForOneCharacter()
        {
            CreateTarget(new Vector3(0f, 0f, 1f), true);
            Physics.SyncTransforms();

            StartAttackWindow(0.18f);
            yield return new WaitForSeconds(0.22f);

            Assert.AreEqual(90f, targetHealth.CurrentHealth, 0.01f,
                "Multiple colliders belonging to one CombatHealth must not multiply one swing's damage.");
        }

        [UnityTest]
        public IEnumerator SeparateAttackWindows_CanHitTheSameCharacterAgain()
        {
            CreateTarget(new Vector3(0f, 0f, 1f), true);
            Physics.SyncTransforms();

            StartAttackWindow(0.12f);
            yield return new WaitForSeconds(0.16f);
            Assert.AreEqual(90f, targetHealth.CurrentHealth, 0.01f);

            StartAttackWindow(0.12f);
            yield return new WaitForSeconds(0.16f);

            Assert.AreEqual(80f, targetHealth.CurrentHealth, 0.01f,
                "A new swing should start a new deduplication window.");
        }

        [UnityTest]
        public IEnumerator ActiveWindow_DoesNotDealDamageOrExpireWhilePaused()
        {
            CreateTarget(new Vector3(0f, 0f, 1f), true);
            Physics.SyncTransforms();

            Time.timeScale = 0f;
            StartAttackWindow(0.18f);
            yield return new WaitForSecondsRealtime(0.06f);

            Assert.AreEqual(100f, targetHealth.CurrentHealth,
                "An active attack window must not apply hits while gameplay is paused.");

            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.22f);

            Assert.AreEqual(90f, targetHealth.CurrentHealth, 0.01f,
                "The remaining active window should resume when gameplay resumes.");
        }

        private void CreateTarget(Vector3 position, bool addDuplicateCollider)
        {
            targetObject = new GameObject("Hit Window Test Target");
            targetObject.layer = TargetLayer;
            targetObject.transform.position = position;

            targetHealth = targetObject.AddComponent<CombatHealth>();
            SphereCollider primary = targetObject.AddComponent<SphereCollider>();
            primary.radius = 0.4f;

            if (addDuplicateCollider)
            {
                GameObject extraCollider = new GameObject("Additional Character Collider");
                extraCollider.layer = TargetLayer;
                extraCollider.transform.SetParent(targetObject.transform, false);
                SphereCollider secondary = extraCollider.AddComponent<SphereCollider>();
                secondary.radius = 0.4f;
            }
        }

        private void StartAttackWindow(float duration)
        {
            MethodInfo method = typeof(PlayerCombatController).GetMethod(
                "ApplyAttackWindow",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.IsNotNull(method, "The active attack-window coroutine must exist.");

            IEnumerator routine = method.Invoke(combat, new object[]
            {
                false, 1, 1f, 0f, 1f, 0f, duration
            }) as IEnumerator;

            Assert.IsNotNull(routine, "The active attack-window method must return a coroutine.");
            combat.StartCoroutine(routine);
        }

        private static void SetPrivateField(object instance, string fieldName, object value)
        {
            FieldInfo field = instance.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.IsNotNull(field, "Expected test field not found: " + fieldName);
            field.SetValue(instance, value);
        }
    }
}
