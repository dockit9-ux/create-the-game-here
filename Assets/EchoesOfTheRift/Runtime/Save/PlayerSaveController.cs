using UnityEngine;
using EchoesOfTheRift.Combat;

namespace EchoesOfTheRift.Save
{
    [DisallowMultipleComponent]
    public sealed class PlayerSaveController : MonoBehaviour
    {
        [SerializeField] private CombatHealth health;
        [SerializeField] private EnergyResource energy;
        [SerializeField] private string currentRegion = "VerdantReach";
        [SerializeField] private int playerLevel = 1;
        [SerializeField] private long experience;
        [SerializeField] private string equippedWeaponId = "weapon.training_sword";

        private void Awake()
        {
            if (health == null) health = GetComponent<CombatHealth>();
            if (energy == null) energy = GetComponent<EnergyResource>();
        }

        public bool SaveNow(out string error)
        {
            var data = new GameSaveData
            {
                currentRegion = currentRegion,
                playerPosition = transform.position,
                playerRotation = transform.rotation,
                playerLevel = playerLevel,
                experience = experience,
                health = health != null ? health.CurrentHealth : 100f,
                energy = energy != null ? energy.Current : 25f,
                equippedWeaponId = equippedWeaponId
            };
            return SaveService.TrySave(data, out error);
        }

        public bool LoadNow(out string error)
        {
            if (!SaveService.TryLoad(out GameSaveData data, out error))
                return false;

            transform.SetPositionAndRotation(data.playerPosition, data.playerRotation);
            currentRegion = string.IsNullOrEmpty(data.currentRegion) ? "VerdantReach" : data.currentRegion;
            playerLevel = Mathf.Max(1, data.playerLevel);
            experience = System.Math.Max(0L, data.experience);
            equippedWeaponId = data.equippedWeaponId;

            if (health != null) health.SetCurrentHealth(data.health);
            if (energy != null) energy.SetCurrent(data.energy);
            return true;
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