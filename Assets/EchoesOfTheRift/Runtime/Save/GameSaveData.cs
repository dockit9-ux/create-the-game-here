using System;
using UnityEngine;

namespace EchoesOfTheRift.Save
{
    [Serializable]
    public sealed class QuestObjectiveProgressSaveData { public string objectiveId; public int progress; }
    [Serializable]
    public sealed class QuestProgressSaveData
    {
        public string questId;
        public QuestObjectiveProgressSaveData[] objectives = Array.Empty<QuestObjectiveProgressSaveData>();
    }
    [Serializable]
    public sealed class InventoryStackSaveData { public string itemId; public int quantity; }
    [Serializable]
    public sealed class WeaponUpgradeSaveData { public string weaponId; public int level; }
    [Serializable]
    public sealed class ArmourUpgradeSaveData { public string armourId; public int level; }

    [Serializable]
    public sealed class GameSaveData
    {
        public int schemaVersion = 8;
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
        public float stamina = 100f;
        public string equippedWeaponId = "weapon.training_sword";
        public string equippedArmourId = "armour.traveler";
        public string[] unlockedWeaponIds = { "weapon.training_sword" };
        public string[] unlockedArmourIds = { "armour.traveler" };
        public WeaponUpgradeSaveData[] weaponUpgrades = Array.Empty<WeaponUpgradeSaveData>();
        public ArmourUpgradeSaveData[] armourUpgrades = Array.Empty<ArmourUpgradeSaveData>();
        // Kept for reading older saves that used one id per item.
        public string[] inventoryItemIds = Array.Empty<string>();
        public InventoryStackSaveData[] inventoryStacks = Array.Empty<InventoryStackSaveData>();
        public int currency;
        public int languageIndex;
        public string[] unlockedTransformationIds = { "form.rift_awakening" };
        public string[] unlockedSkillIds = Array.Empty<string>();
        public string[] completedQuestIds = Array.Empty<string>();
        public QuestProgressSaveData[] activeQuestProgress = Array.Empty<QuestProgressSaveData>();
        public string[] completedBossIds = Array.Empty<string>();
        public string[] discoveredRegionIds = { "VerdantReach" };
        public string[] discoveredLocationIds = Array.Empty<string>();
        public string[] openedCacheIds = Array.Empty<string>();
        public string[] openedDoorIds = Array.Empty<string>();
        public string[] activatedMechanismIds = Array.Empty<string>();
        public string[] destroyedObjectIds = Array.Empty<string>();
        public string[] collectedWorldDropIds = Array.Empty<string>();
        public int qualityPreset = 1;
        public int targetFrameRate = 60;
        public float cameraSensitivity = 0.09f;
        public float controlScale = 1f;
        public bool leftHandedLayout;
        public bool vibrationEnabled = true;
        public bool reducedCameraShake = true;
        public float musicVolume = 0.8f;
        public float soundEffectsVolume = 1f;
        public float ambienceVolume = 0.8f;
        public float renderScale = 0.9f;
        public int textureMipmapLimit = 1;
        public bool shadowsEnabled = true;
        public int shadowQuality = 1;
        public float shadowDistance = 38f;
        public float lodDetailScale = 1f;
        public bool softParticles = true;
    }
}