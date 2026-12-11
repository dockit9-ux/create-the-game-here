using NUnit.Framework;
using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.Tests.EditMode
{
    public sealed class CoreDataContractTests
    {
        [Test]
        public void DamageInfo_ClampsNegativeDamageAndNormalizesDirection()
        {
            var damage = new DamageInfo(
                -10f,
                Vector3.one,
                new Vector3(0f, 0f, 4f),
                null);

            Assert.AreEqual(0f, damage.Amount);
            Assert.AreEqual(Vector3.forward, damage.Direction);
            Assert.IsNull(damage.Source);
            Assert.IsFalse(damage.IsCritical);
        }

        [Test]
        public void DamageInfo_UsesZeroDirectionForDegenerateVector()
        {
            var damage = new DamageInfo(10f, Vector3.zero, Vector3.zero, null);

            Assert.AreEqual(Vector3.zero, damage.Direction);
        }

        [Test]
        public void WeaponDefinition_ClampsInvalidConfigurationValues()
        {
            WeaponDefinition definition = ScriptableObject.CreateInstance<WeaponDefinition>();
            try
            {
                definition.Configure(
                    "weapon.test",
                    WeaponCategory.Spear,
                    -1f,
                    -2f,
                    0f,
                    0f,
                    -5f,
                    -10,
                    0);

                Assert.AreEqual("weapon.test", definition.WeaponId);
                Assert.AreEqual(WeaponCategory.Spear, definition.Category);
                Assert.AreEqual(0.1f, definition.LightDamage);
                Assert.AreEqual(0.1f, definition.HeavyDamage);
                Assert.AreEqual(0.2f, definition.AttackRadius);
                Assert.AreEqual(0.1f, definition.AttackReach);
                Assert.AreEqual(0f, definition.EnergyPerHit);
                Assert.AreEqual(0, definition.UnlockCost);
                Assert.AreEqual(1, definition.UpgradeCostBase);
            }
            finally
            {
                Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void QuestDefinition_HandlesNullObjectivesAndNegativeRewards()
        {
            QuestDefinition definition = ScriptableObject.CreateInstance<QuestDefinition>();
            try
            {
                definition.Configure(
                    "quest.test",
                    "مهمة اختبار",
                    "وصف",
                    null,
                    -50,
                    -10,
                    "Test Quest",
                    "Description");

                Assert.AreEqual("quest.test", definition.QuestId);
                Assert.That(definition.DisplayTitle, Is.EqualTo("مهمة اختبار").Or.EqualTo("Test Quest"));
                Assert.IsEmpty(definition.Objectives);
                Assert.AreEqual(0, definition.ExperienceReward);
                Assert.AreEqual(0, definition.CurrencyReward);
            }
            finally
            {
                Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void GameSaveData_UsesCurrentSchemaAndSafeCollectionDefaults()
        {
            var data = new GameSaveData();

            Assert.AreEqual(SaveService.CurrentSchemaVersion, data.schemaVersion);
            Assert.AreEqual(3, SaveService.SaveSlotCount);
            Assert.IsNotNull(data.unlockedWeaponIds);
            Assert.IsNotNull(data.unlockedArmourIds);
            Assert.IsNotNull(data.inventoryStacks);
            Assert.IsNotNull(data.activeQuestProgress);
            Assert.IsNotNull(data.discoveredLocationIds);
            Assert.AreEqual(60, data.targetFrameRate);
        }

        [Test]
        public void SaveService_RejectsInvalidSlotNumbersWithoutTouchingSaveFiles()
        {
            Assert.IsFalse(SaveService.TryLoadSlot(0, out GameSaveData ignoredData, out string loadError));
            Assert.IsNotNull(loadError);
            Assert.IsNull(ignoredData);

            Assert.IsFalse(SaveService.DeleteSaveInSlot(4, out string deleteError));
            Assert.IsNotNull(deleteError);
        }
    }
}
