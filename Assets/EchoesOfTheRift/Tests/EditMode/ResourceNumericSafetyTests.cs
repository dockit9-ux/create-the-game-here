using NUnit.Framework;
using UnityEngine;
using EchoesOfTheRift.Combat;

namespace EchoesOfTheRift.Tests.EditMode
{
    public sealed class ResourceNumericSafetyTests
    {
        [Test]
        public void DamageInfo_SanitizesNonFiniteAmountsAndVectors()
        {
            var damage = new DamageInfo(
                float.PositiveInfinity,
                new Vector3(float.NaN, float.PositiveInfinity, 0f),
                new Vector3(float.NegativeInfinity, 0f, 0f),
                null);

            Assert.AreEqual(0f, damage.Amount);
            Assert.AreEqual(Vector3.zero, damage.Point);
            Assert.AreEqual(Vector3.zero, damage.Direction);

            var nanDamage = new DamageInfo(float.NaN, Vector3.zero, Vector3.zero, null);
            Assert.AreEqual(0f, nanDamage.Amount);
        }

        [Test]
        public void EnergyResource_RejectsNonFiniteMutationsWithoutCorruptingState()
        {
            GameObject owner = new GameObject("EnergyResource numeric safety test");
            try
            {
                EnergyResource resource = owner.AddComponent<EnergyResource>();
                float originalCurrent = resource.Current;
                float originalMaximum = resource.Maximum;

                Assert.IsFalse(resource.TrySpend(float.NaN));
                Assert.IsFalse(resource.TrySpend(float.PositiveInfinity));
                Assert.IsFalse(resource.TrySpend(float.NegativeInfinity));

                resource.Restore(float.NaN);
                resource.Restore(float.PositiveInfinity);
                resource.SetCurrent(float.NaN);
                resource.SetMaximum(float.PositiveInfinity);

                Assert.AreEqual(originalCurrent, resource.Current);
                Assert.AreEqual(originalMaximum, resource.Maximum);
                Assert.IsFalse(float.IsNaN(resource.Current));
                Assert.IsFalse(float.IsInfinity(resource.Current));
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void StaminaResource_RejectsNonFiniteMutationsWithoutCorruptingState()
        {
            GameObject owner = new GameObject("StaminaResource numeric safety test");
            try
            {
                StaminaResource resource = owner.AddComponent<StaminaResource>();
                float originalCurrent = resource.Current;
                float originalMaximum = resource.Maximum;

                Assert.IsFalse(resource.CanSpend(float.NaN));
                Assert.IsFalse(resource.TrySpend(float.PositiveInfinity));
                Assert.IsFalse(resource.TrySpend(float.NegativeInfinity));

                resource.Restore(float.NaN);
                resource.Restore(float.PositiveInfinity);
                resource.SetCurrent(float.NaN);
                resource.SetMaximum(float.PositiveInfinity);

                Assert.AreEqual(originalCurrent, resource.Current);
                Assert.AreEqual(originalMaximum, resource.Maximum);
                Assert.IsFalse(float.IsNaN(resource.Current));
                Assert.IsFalse(float.IsInfinity(resource.Current));
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void CombatHealth_RejectsNonFiniteMutationsWithoutCorruptingState()
        {
            GameObject owner = new GameObject("CombatHealth numeric safety test");
            try
            {
                CombatHealth health = owner.AddComponent<CombatHealth>();
                float originalCurrent = health.CurrentHealth;
                float originalMaximum = health.MaximumHealth;

                health.ReceiveDamage(new DamageInfo(float.PositiveInfinity, Vector3.zero, Vector3.zero, null));
                health.Restore(float.NaN);
                health.Restore(float.PositiveInfinity);
                health.SetCurrentHealth(float.NaN);
                health.SetMaximumHealth(float.PositiveInfinity);
                health.SetEquipmentHealthBonus(float.NaN);
                health.SetEquipmentDamageMultiplier(float.NaN);
                health.SetTransformationDamageMultiplier(float.PositiveInfinity);
                health.SetInvulnerableFor(float.PositiveInfinity);

                Assert.AreEqual(originalCurrent, health.CurrentHealth);
                Assert.AreEqual(originalMaximum, health.MaximumHealth);
                Assert.IsTrue(health.IsAlive);
                Assert.IsFalse(float.IsNaN(health.CurrentHealth));
                Assert.IsFalse(float.IsInfinity(health.CurrentHealth));
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }
    }
}