using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace EchoesOfTheRift.Save
{
    public static class SaveService
    {
        public const int CurrentSchemaVersion = 8;
        public const int SaveSlotCount = 3;
        private const string LegacySaveFileName = "echoes-save.json";
        private const string SaveSlotPrefix = "echoes-save-slot-";
        private const string ActiveSlotPreferenceKey = "eotr.save.activeSlot";
        private const string TemporarySuffix = ".tmp";
        private const string BackupSuffix = ".bak";

        public static int ActiveSlot =>
            Mathf.Clamp(PlayerPrefs.GetInt(ActiveSlotPreferenceKey, 1), 1, SaveSlotCount);

        private static string SlotSavePath(int slot) =>
            Path.Combine(Application.persistentDataPath, SaveSlotPrefix + slot + ".json");
        private static string LegacySavePath =>
            Path.Combine(Application.persistentDataPath, LegacySaveFileName);
        private static string SavePath => SlotSavePath(ActiveSlot);
        private static string TemporaryPath => SavePath + TemporarySuffix;
        private static string BackupPath => SavePath + BackupSuffix;
        private static string LegacyBackupPath => LegacySavePath + BackupSuffix;

        public static bool SelectSlot(int slot, out string error)
        {
            error = null;
            if (slot < 1 || slot > SaveSlotCount)
            {
                error = "Save slot must be between 1 and " + SaveSlotCount + ".";
                return false;
            }
            PlayerPrefs.SetInt(ActiveSlotPreferenceKey, slot);
            PlayerPrefs.Save();
            return true;
        }

        public static bool HasValidSaveInSlot(int slot)
        {
            if (slot < 1 || slot > SaveSlotCount) return false;
            string path = SlotSavePath(slot);
            if (TryRead(path, out _, out _) || TryRead(path + BackupSuffix, out _, out _))
                return true;

            // Preserve the original single-save project as slot 1.
            return slot == 1 &&
                (TryRead(LegacySavePath, out _, out _) ||
                 TryRead(LegacyBackupPath, out _, out _));
        }

        public static bool TrySave(GameSaveData data, out string error)
        {
            error = null;
            if (data == null)
            {
                error = "Save data is null.";
                return false;
            }

            data.schemaVersion = CurrentSchemaVersion;
            string json = JsonUtility.ToJson(data, true);

            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                if (File.Exists(TemporaryPath)) File.Delete(TemporaryPath);

                using (var stream = new FileStream(TemporaryPath, FileMode.CreateNew,
                           FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    writer.Write(json);
                    writer.Flush();
                    stream.Flush();
                }

                if (File.Exists(SavePath)) File.Copy(SavePath, BackupPath, true);
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(TemporaryPath, SavePath);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                try
                {
                    if (!File.Exists(SavePath) && File.Exists(BackupPath))
                        File.Copy(BackupPath, SavePath, true);
                }
                catch (Exception recoveryException)
                {
                    error += " | Backup recovery failed: " + recoveryException.Message;
                }
                return false;
            }
        }

        public static bool TryLoad(out GameSaveData data, out string error)
        {
            return TryLoadSlot(ActiveSlot, out data, out error);
        }

        public static bool TryLoadSlot(int slot, out GameSaveData data, out string error)
        {
            data = null;
            error = null;
            if (slot < 1 || slot > SaveSlotCount)
            {
                error = "Invalid save slot: " + slot;
                return false;
            }

            string primaryPath = SlotSavePath(slot);
            if (TryRead(primaryPath, out data, out string primaryError)) return true;
            if (TryRead(primaryPath + BackupSuffix, out data, out string backupError))
            {
                error = "Slot save unavailable; recovered from backup. " + primaryError;
                return true;
            }

            if (slot == 1)
            {
                if (TryRead(LegacySavePath, out data, out string legacyError))
                {
                    error = "Loaded the original single-slot save; it will migrate to slot 1 on the next save. " + legacyError;
                    return true;
                }
                if (TryRead(LegacyBackupPath, out data, out string legacyBackupError))
                {
                    error = "Recovered the original single-slot backup. " + legacyBackupError;
                    return true;
                }
            }

            error = "No valid save in slot " + slot + ". Primary: " + primaryError +
                " Backup: " + backupError;
            return false;
        }

        private static bool TryRead(string path, out GameSaveData data, out string error)
        {
            data = null;
            error = null;
            try
            {
                if (!File.Exists(path))
                {
                    error = "File does not exist: " + Path.GetFileName(path);
                    return false;
                }

                GameSaveData loaded = JsonUtility.FromJson<GameSaveData>(
                    File.ReadAllText(path, Encoding.UTF8));
                if (loaded == null)
                {
                    error = "Save file could not be parsed.";
                    return false;
                }

                if (loaded.schemaVersion < 1 || loaded.schemaVersion > CurrentSchemaVersion)
                {
                    error = "Unsupported save schema version: " + loaded.schemaVersion;
                    return false;
                }

                if (loaded.schemaVersion == 1)
                {
                    // Schema 1 fields are retained; schema 2 adds RPG/quest fields.
                    loaded.skillPoints = 0;
                    loaded.vitality = loaded.strength = loaded.agility = loaded.spirit = 0;
                    loaded.unlockedSkillIds = Array.Empty<string>();
                    loaded.activeQuestProgress = Array.Empty<QuestProgressSaveData>();
                    loaded.discoveredRegionIds = new[] { "VerdantReach" };
                    loaded.discoveredLocationIds = Array.Empty<string>();
                    loaded.schemaVersion = 2;
                }

                if (loaded.schemaVersion == 2)
                {
                    loaded.inventoryStacks = Array.Empty<InventoryStackSaveData>();
                    loaded.currency = 0;
                    loaded.languageIndex = 0;
                    loaded.completedBossIds = Array.Empty<string>();
                    loaded.schemaVersion = 3;
                }

                if (loaded.schemaVersion == 3)
                {
                    loaded.equippedArmourId = "armour.traveler";
                    loaded.unlockedWeaponIds = new[] { loaded.equippedWeaponId ?? "weapon.training_sword" };
                    loaded.unlockedArmourIds = new[] { "armour.traveler" };
                    loaded.weaponUpgrades = Array.Empty<WeaponUpgradeSaveData>();
                    loaded.armourUpgrades = Array.Empty<ArmourUpgradeSaveData>();
                    loaded.schemaVersion = 4;
                }

                if (loaded.schemaVersion == 4)
                {
                    loaded.qualityPreset = 1;
                    loaded.targetFrameRate = 60;
                    loaded.cameraSensitivity = 0.09f;
                    loaded.controlScale = 1f;
                    loaded.leftHandedLayout = false;
                    loaded.vibrationEnabled = true;
                    loaded.reducedCameraShake = true;
                    loaded.musicVolume = 0.8f;
                    loaded.soundEffectsVolume = 1f;
                    loaded.ambienceVolume = 0.8f;
                    loaded.schemaVersion = 5;
                }

                if (loaded.schemaVersion == 5)
                {
                    loaded.stamina = 100f;
                    loaded.schemaVersion = 6;
                }

                if (loaded.schemaVersion == 6)
                {
                    loaded.openedCacheIds = Array.Empty<string>();
                    loaded.openedDoorIds = Array.Empty<string>();
                    loaded.activatedMechanismIds = Array.Empty<string>();
                    loaded.destroyedObjectIds = Array.Empty<string>();
                    loaded.collectedWorldDropIds = Array.Empty<string>();
                    loaded.schemaVersion = 7;
                }

                if (loaded.schemaVersion == 7)
                {
                    // Preserve all progression/world data while adding mobile graphics preferences.
                    loaded.renderScale = 0.9f;
                    loaded.textureMipmapLimit = 1;
                    loaded.shadowsEnabled = true;
                    loaded.shadowQuality = 1;
                    loaded.shadowDistance = 38f;
                    loaded.lodDetailScale = 1f;
                    loaded.softParticles = true;
                    loaded.schemaVersion = CurrentSchemaVersion;
                }

                if (loaded.inventoryItemIds == null) loaded.inventoryItemIds = Array.Empty<string>();
                if (loaded.unlockedWeaponIds == null)
                    loaded.unlockedWeaponIds = new[] { loaded.equippedWeaponId ?? "weapon.training_sword" };
                if (loaded.unlockedArmourIds == null) loaded.unlockedArmourIds = new[] { "armour.traveler" };
                if (loaded.weaponUpgrades == null) loaded.weaponUpgrades = Array.Empty<WeaponUpgradeSaveData>();
                if (loaded.armourUpgrades == null) loaded.armourUpgrades = Array.Empty<ArmourUpgradeSaveData>();
                if (loaded.inventoryStacks == null) loaded.inventoryStacks = Array.Empty<InventoryStackSaveData>();
                if (loaded.completedBossIds == null) loaded.completedBossIds = Array.Empty<string>();
                loaded.currency = Mathf.Max(0, loaded.currency);
                loaded.languageIndex = Mathf.Clamp(loaded.languageIndex, 0, 1);
                if (loaded.unlockedTransformationIds == null)
                    loaded.unlockedTransformationIds = new[] { "form.rift_awakening" };
                if (loaded.unlockedSkillIds == null) loaded.unlockedSkillIds = Array.Empty<string>();
                if (loaded.completedQuestIds == null) loaded.completedQuestIds = Array.Empty<string>();
                if (loaded.activeQuestProgress == null)
                    loaded.activeQuestProgress = Array.Empty<QuestProgressSaveData>();
                if (loaded.discoveredRegionIds == null)
                    loaded.discoveredRegionIds = new[] { "VerdantReach" };
                if (loaded.discoveredLocationIds == null)
                    loaded.discoveredLocationIds = Array.Empty<string>();
                if (loaded.openedCacheIds == null) loaded.openedCacheIds = Array.Empty<string>();
                if (loaded.openedDoorIds == null) loaded.openedDoorIds = Array.Empty<string>();
                if (loaded.activatedMechanismIds == null) loaded.activatedMechanismIds = Array.Empty<string>();
                if (loaded.destroyedObjectIds == null) loaded.destroyedObjectIds = Array.Empty<string>();
                if (loaded.collectedWorldDropIds == null) loaded.collectedWorldDropIds = Array.Empty<string>();

                data = loaded;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        public static bool DeleteSave(out string error)
        {
            return DeleteSaveInSlot(ActiveSlot, out error);
        }

        public static bool DeleteSaveInSlot(int slot, out string error)
        {
            error = null;
            if (slot < 1 || slot > SaveSlotCount)
            {
                error = "Invalid save slot: " + slot;
                return false;
            }

            try
            {
                string path = SlotSavePath(slot);
                DeleteIfExists(path);
                DeleteIfExists(path + BackupSuffix);
                DeleteIfExists(path + TemporarySuffix);

                if (slot == 1)
                {
                    DeleteIfExists(LegacySavePath);
                    DeleteIfExists(LegacyBackupPath);
                    DeleteIfExists(LegacySavePath + TemporarySuffix);
                }
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}