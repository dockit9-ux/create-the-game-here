using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Save
{
    [DisallowMultipleComponent]
    public sealed class PlayerSaveController : MonoBehaviour
    {
        [SerializeField] private CombatHealth health;
        [SerializeField] private EnergyResource energy;
        [SerializeField] private PlayerProgression progression;
        [SerializeField] private QuestLog questLog;
        [SerializeField] private WorldDiscoveryState discoveryState;
        [SerializeField] private string currentRegion = "VerdantReach";
        [SerializeField] private string equippedWeaponId = "weapon.training_sword";

        private void Awake()
        {
            if (health == null) health = GetComponent<CombatHealth>();
            if (energy == null) energy = GetComponent<EnergyResource>();
            if (progression == null) progression = GetComponent<PlayerProgression>();
            if (questLog == null) questLog = GetComponent<QuestLog>();
            if (discoveryState == null) discoveryState = GetComponent<WorldDiscoveryState>();
        }

        public string CurrentRegion => currentRegion;

        private void Start()
        {
            // On a first launch there is no file; the authored starting quest remains active.
            if (SaveService.TryLoad(out GameSaveData data, out _))
                ApplyLoadedData(data);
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
                equippedWeaponId = equippedWeaponId
            };

            progression?.Capture(data);
            questLog?.Capture(data);
            discoveryState?.Capture(data);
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
            currentRegion = string.IsNullOrWhiteSpace(data.currentRegion) ? "VerdantReach" : data.currentRegion;
            equippedWeaponId = string.IsNullOrWhiteSpace(data.equippedWeaponId)
                ? "weapon.training_sword" : data.equippedWeaponId;

            progression?.Restore(data);
            questLog?.Restore(data);
            discoveryState?.Restore(data);
            transform.SetPositionAndRotation(data.playerPosition, data.playerRotation);
            if (health != null) health.SetCurrentHealth(data.health);
            if (energy != null) energy.SetCurrent(data.energy);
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