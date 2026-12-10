using System;
using UnityEngine;

namespace EchoesOfTheRift.Save
{
    [Serializable]
    public sealed class GameSaveData
    {
        public int schemaVersion = 1;
        public string currentRegion = "VerdantReach";
        public Vector3 playerPosition;
        public Quaternion playerRotation;
        public int playerLevel = 1;
        public long experience;
        public float health = 100f;
        public float energy = 25f;
        public string equippedWeaponId = "weapon.training_sword";
        public string[] inventoryItemIds = Array.Empty<string>();
        public string[] unlockedTransformationIds = { "form.rift_awakening" };
        public string[] completedQuestIds = Array.Empty<string>();
    }
}