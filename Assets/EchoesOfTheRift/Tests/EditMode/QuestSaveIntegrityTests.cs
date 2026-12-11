using NUnit.Framework;
using UnityEngine;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.Tests.EditMode
{
    public sealed class QuestSaveIntegrityTests
    {
        [Test]
        public void Restore_DeduplicatesActiveQuestRecordsAndSaturatesLargeProgressSignals()
        {
            GameObject owner = new GameObject("Quest save integrity test");
            QuestDefinition definition = ScriptableObject.CreateInstance<QuestDefinition>();
            try
            {
                var objective = new QuestObjectiveDefinition();
                objective.Configure(
                    "objective.test",
                    "quest.test.signal",
                    "اجمع ثلاث شظايا",
                    3,
                    "Collect three shards");
                definition.Configure(
                    "quest.test",
                    "مهمة الاختبار",
                    "اختبار سلامة الحفظ",
                    new[] { objective },
                    0,
                    25,
                    "Integrity Test",
                    "Save integrity regression test");

                PlayerInventory inventory = owner.AddComponent<PlayerInventory>();
                inventory.Configure(new InventoryItemDefinition[0], null, null);

                QuestLog questLog = owner.AddComponent<QuestLog>();
                questLog.Configure(new[] { definition }, null, inventory);

                var savedQuest = new QuestProgressSaveData
                {
                    questId = "quest.test",
                    objectives = new[]
                    {
                        new QuestObjectiveProgressSaveData
                        {
                            objectiveId = "objective.test",
                            progress = 2
                        }
                    }
                };
                var data = new GameSaveData
                {
                    activeQuestProgress = new[] { savedQuest, savedQuest }
                };

                questLog.Restore(data);

                Assert.AreEqual(1, questLog.ActiveQuests.Count,
                    "A duplicated save record must not create a second active quest instance.");

                QuestSignalBus.Publish("quest.test.signal", int.MaxValue);

                Assert.IsTrue(questLog.IsCompleted("quest.test"),
                    "Large positive progress must saturate at the required count instead of overflowing.");
                Assert.AreEqual(1, questLog.CompletedQuestIds.Count);
                Assert.AreEqual(25, inventory.Currency,
                    "Duplicate save records must not grant the quest reward more than once.");
                Assert.AreEqual(0, questLog.ActiveQuests.Count);
            }
            finally
            {
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(definition);
            }
        }
    }
}
