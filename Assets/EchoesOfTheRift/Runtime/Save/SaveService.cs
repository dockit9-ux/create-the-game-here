using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace EchoesOfTheRift.Save
{
    public static class SaveService
    {
        public const int CurrentSchemaVersion = 5;
        private const string SaveFileName = "echoes-save.json";
        private const string TemporarySuffix = ".tmp";
        private const string BackupSuffix = ".bak";

        private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);
        private static string TemporaryPath => SavePath + TemporarySuffix;
        private static string BackupPath => SavePath + BackupSuffix;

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
            data = null;
            error = null;
            if (TryRead(SavePath, out data, out string primaryError)) return true;
            if (TryRead(BackupPath, out data, out string backupError))
            {
                error = "Primary save unavailable; restored from backup. " + primaryError;
                return true;
            }

            error = "No valid save found. Primary: " + primaryError + " Backup: " + backupError;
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
            error = null;
            try
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
                if (File.Exists(BackupPath)) File.Delete(BackupPath);
                if (File.Exists(TemporaryPath)) File.Delete(TemporaryPath);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }
    }
}