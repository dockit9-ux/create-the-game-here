using UnityEngine;
using EchoesOfTheRift.Bosses;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Transformations;
using EchoesOfTheRift.World;
using EchoesOfTheRift.Settings;

namespace EchoesOfTheRift.Save
{
    [DisallowMultipleComponent]
    public sealed class PlayerSaveController : MonoBehaviour
    {
        [SerializeField] private CombatHealth health;
        [SerializeField] private EnergyResource energy;
        [SerializeField] private StaminaResource stamina;
        [SerializeField] private PlayerProgression progression;
        [SerializeField] private QuestLog questLog;
        [SerializeField] private WorldDiscoveryState discoveryState;
        [SerializeField] private WorldPersistentState worldPersistentState;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private PlayerEquipment equipment;
        [SerializeField] private GameSettingsController settings;
        [SerializeField] private BossProgression bossProgression;
        [SerializeField] private TransformationController transformations;
        [SerializeField] private string currentRegion = "VerdantReach";
        [SerializeField] private string equippedWeaponId = "weapon.training_sword";

        private bool isApplyingLoadedData;

        public string CurrentRegion => currentRegion;

        private void Awake()
        {
            if (health == null) health = GetComponent<CombatHealth>();
            if (energy == null) energy = GetComponent<EnergyResource>();
            if (stamina == null) stamina = GetComponent<StaminaResource>();
            if (progression == null) progression = GetComponent<PlayerProgression>();
            if (questLog == null) questLog = GetComponent<QuestLog>();
            if (discoveryState == null) discoveryState = GetComponent<WorldDiscoveryState>();
            if (worldPersistentState == null) worldPersistentState = GetComponent<WorldPersistentState>();
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
            if (equipment == null) equipment = GetComponent<PlayerEquipment>();
            if (settings == null) settings = GetComponent<GameSettingsController>();
            if (bossProgression == null) bossProgression = GetComponent<BossProgression>();
            if (transformations == null) transformations = GetComponent<TransformationController>();
        }

        private void OnEnable()
        {
            if (discoveryState != null)
            {
                discoveryState.RegionDiscovered += SaveAfterDiscovery;
                discoveryState.LocationDiscovered += SaveAfterDiscovery;
            }
            if (questLog != null) questLog.ProgressChanged += SaveAfterQuestProgress;
        }

        private void OnDisable()
        {
            if (discoveryState != null)
            {
                discoveryState.RegionDiscovered -= SaveAfterDiscovery;
                discoveryState.LocationDiscovered -= SaveAfterDiscovery;
            }
            if (questLog != null) questLog.ProgressChanged -= SaveAfterQuestProgress;
        }

        private void SaveAfterQuestProgress()
        {
            if (isApplyingLoadedData) return;
            if (!SaveNow(out string error))
                Debug.LogWarning("Quest progress checkpoint failed: " + error, this);
        }

        private void Start()
        {
            if (SaveService.TryLoad(out GameSaveData data, out _))
                ApplyLoadedData(data);
        }

        private void SaveAfterDiscovery(string discoveredId)
        {
            if (!SaveNow(out string error))
                Debug.LogWarning("Discovery checkpoint failed for " + discoveredId + ": " + error, this);
        }

        public bool SaveNow(out string error)
        {
            var data = new GameSaveData
            {
                currentRegion = currentRegion,
                playerPosition = transform.position,
                playerRotation = transform.rotation,
                health = health != null ? health.CurrentHealth : 100f,
                energy = energy != null ? energy.Current : 25f,
                stamina = stamina != null ? stamina.Current : 100f,
                equippedWeaponId = equippedWeaponId,
                languageIndex = (int)GameLocale.CurrentLanguage
            };

            progression?.Capture(data);
            questLog?.Capture(data);
            discoveryState?.Capture(data);
            worldPersistentState?.Capture(data);
            inventory?.Capture(data);
            equipment?.Capture(data);
            settings?.Capture(data);
            equippedWeaponId = data.equippedWeaponId;
            bossProgression?.Capture(data);
            transformations?.Capture(data);
            return SaveService.TrySave(data, out error);
        }

        public bool LoadNow(out string error)
        {
            if (!SaveService.TryLoad(out GameSaveData data, out error)) return false;
            ApplyLoadedData(data);
            return true;
        }

        public void SetCurrentRegion(string regionId)
        {
            if (!string.IsNullOrWhiteSpace(regionId)) currentRegion = regionId;
        }

        public void SetEquippedWeaponId(string weaponId)
        {
            if (!string.IsNullOrWhiteSpace(weaponId)) equippedWeaponId = weaponId;
        }

        private void ApplyLoadedData(GameSaveData data)
        {
            if (data == null) return;
            isApplyingLoadedData = true;
            try
            {
                currentRegion = string.IsNullOrWhiteSpace(data.currentRegion)
                    ? "VerdantReach" : data.currentRegion;
                equippedWeaponId = string.IsNullOrWhiteSpace(data.equippedWeaponId)
                    ? "weapon.training_sword" : data.equippedWeaponId;

                GameLocale.RestoreLanguageIndex(data.languageIndex);
                progression?.Restore(data);
                questLog?.Restore(data);
                discoveryState?.Restore(data);
                worldPersistentState?.Restore(data);
                inventory?.Restore(data);
                equipment?.Restore(data);
                settings?.Restore(data);
                equippedWeaponId = equipment != null ? equipment.EquippedWeaponId : data.equippedWeaponId;
                bossProgression?.Restore(data);
                transformations?.Restore(data);
                transform.SetPositionAndRotation(data.playerPosition, data.playerRotation);
                if (health != null) health.SetCurrentHealth(data.health);
                if (energy != null) energy.SetCurrent(data.energy);
                if (stamina != null) stamina.SetCurrent(data.stamina);
            }
            finally
            {
                isApplyingLoadedData = false;
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveAutomatically();
        }

        private void OnApplicationQuit()
        {
            SaveAutomatically();
        }

        private void SaveAutomatically()
        {
            if (!SaveNow(out string error))
                Debug.LogWarning("EOTR auto-save did not complete: " + error, this);
        }
    }
}