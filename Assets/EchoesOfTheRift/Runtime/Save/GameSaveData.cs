using System;
using UnityEngine;

namespace EchoesOfTheRift.Save
{
    [Serializable]
    public sealed class QuestObjectiveProgressSaveData
    {
        public string objectiveId;
        public int progress;
    }

    [Serializable]
    public sealed class QuestProgressSaveData
    {
        public string questId;
        public QuestObjectiveProgressSaveData[] objectives = Array.Empty<QuestObjectiveProgressSaveData>();
    }

    [Serializable]
    public sealed class GameSaveData
    {
        public int schemaVersion = 2;
        public string currentRegion = "VerdantReach";
        public Vector3 playerPosition;
        public Quaternion playerRotation;
        public int playerLevel = 1;
        public long experience;
        public int skillPoints;
        public int vitality;
        public int strength;
        public int agility;
        public int spirit;
        public float health = 100f;
        public float energy = 25f;
        public string equippedWeaponId = "weapon.training_sword";
        public string[] inventoryItemIds = Array.Empty<string>();
        public string[] unlockedTransformationIds = { "form.rift_awakening" };
        public string[] unlockedSkillIds = Array.Empty<string>();
        public string[] completedQuestIds = Array.Empty<string>();
        public QuestProgressSaveData[] activeQuestProgress = Array.Empty<QuestProgressSaveData>();
        public string[] discoveredRegionIds = { "VerdantReach" };
        public string[] discoveredLocationIds = Array.Empty<string>();
    }
}