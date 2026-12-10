using System;
using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Player;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.Inventory
{
    [DisallowMultipleComponent]
    public sealed class PlayerEquipment : MonoBehaviour
    {
        private const int MaximumWeaponUpgradeLevel = 5;

        [Header("Catalogues")]
        [SerializeField] private WeaponDefinition[] weaponCatalogue;
        [SerializeField] private ArmourDefinition[] armourCatalogue;
        [SerializeField] private WeaponDefinition startingWeapon;
        [SerializeField] private ArmourDefinition startingArmour;

        [Header("Actor services")]
        [SerializeField] private PlayerCombatController combatController;
        [SerializeField] private CombatHealth health;
        [SerializeField] private PlayerInventory inventory;

        [Header("Persistent equipment state")]
        [SerializeField] private List<string> unlockedWeaponIds = new List<string>();
        [SerializeField] private List<string> unlockedArmourIds = new List<string>();
        [SerializeField] private List<WeaponUpgradeSaveData> weaponUpgrades = new List<WeaponUpgradeSaveData>();
        [SerializeField] private List<ArmourUpgradeSaveData> armourUpgrades = new List<ArmourUpgradeSaveData>();
        [SerializeField] private string equippedWeaponId = "weapon.training_sword";
        [SerializeField] private string equippedArmourId = "armour.traveler";

        public event Action EquipmentChanged;
        public IReadOnlyList<string> UnlockedWeaponIds => unlockedWeaponIds;
        public IReadOnlyList<string> UnlockedArmourIds => unlockedArmourIds;
        public string EquippedWeaponId => equippedWeaponId;
        public string EquippedArmourId => equippedArmourId;
        public int EquippedWeaponUpgradeLevel => GetWeaponUpgradeLevel(equippedWeaponId);
        public int EquippedArmourUpgradeLevel => GetArmourUpgradeLevel(equippedArmourId);
        public WeaponDefinition EquippedWeapon => FindWeapon(equippedWeaponId);
        public ArmourDefinition EquippedArmour => FindArmour(equippedArmourId);
        public WeaponDefinition[] WeaponCatalogue => weaponCatalogue ?? Array.Empty<WeaponDefinition>();
        public ArmourDefinition[] ArmourCatalogue => armourCatalogue ?? Array.Empty<ArmourDefinition>();
        public int GetWeaponUpgradeLevelFor(string id) => GetWeaponUpgradeLevel(id);
        public int GetArmourUpgradeLevelFor(string id) => GetArmourUpgradeLevel(id);
        public WeaponDefinition[] WeaponCatalogue => weaponCatalogue ?? Array.Empty<WeaponDefinition>();
        public ArmourDefinition[] ArmourCatalogue => armourCatalogue ?? Array.Empty<ArmourDefinition>();
        public int GetWeaponUpgradeLevelFor(string id) => GetWeaponUpgradeLevel(id);
        public int GetArmourUpgradeLevelFor(string id) => GetArmourUpgradeLevel(id);
        public WeaponDefinition GetWeaponDefinition(string id) => FindWeapon(id);
        public ArmourDefinition GetArmourDefinition(string id) => FindArmour(id);

        private void Awake()
        {
            if (combatController == null) combatController = GetComponent<PlayerCombatController>();
            if (health == null) health = GetComponent<CombatHealth>();
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
            EnsureCollections();
        }

        private void Start()
        {
            ApplyEquipment();
        }

        public void Configure(WeaponDefinition[] weapons, WeaponDefinition initialWeapon,
            ArmourDefinition[] armours, ArmourDefinition initialArmour,
            PlayerCombatController combat, CombatHealth actorHealth, PlayerInventory playerInventory)
        {
            weaponCatalogue = weapons;
            startingWeapon = initialWeapon;
            armourCatalogue = armours;
            startingArmour = initialArmour;
            combatController = combat;
            health = actorHealth;
            inventory = playerInventory;
            EnsureCollections();

            if (startingWeapon != null && !unlockedWeaponIds.Contains(startingWeapon.WeaponId))
                unlockedWeaponIds.Add(startingWeapon.WeaponId);
            if (startingArmour != null && !unlockedArmourIds.Contains(startingArmour.ArmourId))
                unlockedArmourIds.Add(startingArmour.ArmourId);

            if (string.IsNullOrWhiteSpace(equippedWeaponId))
                equippedWeaponId = startingWeapon != null ? startingWeapon.WeaponId : string.Empty;
            if (string.IsNullOrWhiteSpace(equippedArmourId))
                equippedArmourId = startingArmour != null ? startingArmour.ArmourId : string.Empty;

            ApplyEquipment();
        }

        public bool IsWeaponUnlocked(string id) => unlockedWeaponIds.Contains(id);
        public bool IsArmourUnlocked(string id) => unlockedArmourIds.Contains(id);

        public bool TryUnlockWeapon(string weaponId)
        {
            WeaponDefinition weapon = FindWeapon(weaponId);
            if (weapon == null || IsWeaponUnlocked(weaponId) || !TrySpendCurrency(weapon.UnlockCost))
                return false;
            unlockedWeaponIds.Add(weaponId);
            EquipmentChanged?.Invoke();
            return true;
        }

        public bool TryEquipWeapon(string weaponId)
        {
            WeaponDefinition weapon = FindWeapon(weaponId);
            if (weapon == null || !IsWeaponUnlocked(weaponId) ||
                combatController == null || !combatController.EquipWeapon(weapon))
                return false;
            equippedWeaponId = weaponId;
            ApplyEquipment();
            EquipmentChanged?.Invoke();
            return true;
        }

        public bool TryUpgradeEquippedWeapon()
        {
            WeaponDefinition weapon = FindWeapon(equippedWeaponId);
            if (weapon == null || !IsWeaponUnlocked(equippedWeaponId)) return false;
            int level = GetWeaponUpgradeLevel(equippedWeaponId);
            if (level >= MaximumWeaponUpgradeLevel ||
                !TrySpendCurrency(weapon.UpgradeCostBase * (level + 1)))
                return false;
            SetWeaponUpgradeLevel(equippedWeaponId, level + 1);
            ApplyEquipment();
            EquipmentChanged?.Invoke();
            return true;
        }

        public bool TryUnlockArmour(string armourId)
        {
            ArmourDefinition armour = FindArmour(armourId);
            if (armour == null || IsArmourUnlocked(armourId) || !TrySpendCurrency(armour.UnlockCost))
                return false;
            unlockedArmourIds.Add(armourId);
            EquipmentChanged?.Invoke();
            return true;
        }

        public bool TryEquipArmour(string armourId)
        {
            if (FindArmour(armourId) == null || !IsArmourUnlocked(armourId)) return false;
            equippedArmourId = armourId;
            ApplyEquipment();
            EquipmentChanged?.Invoke();
            return true;
        }

        public bool TryUpgradeEquippedArmour()
        {
            ArmourDefinition armour = FindArmour(equippedArmourId);
            if (armour == null || !IsArmourUnlocked(equippedArmourId)) return false;
            int level = GetArmourUpgradeLevel(equippedArmourId);
            if (level >= armour.MaximumUpgradeLevel ||
                !TrySpendCurrency(armour.UpgradeCostBase * (level + 1)))
                return false;
            SetArmourUpgradeLevel(equippedArmourId, level + 1);
            ApplyEquipment();
            EquipmentChanged?.Invoke();
            return true;
        }

        public void Capture(GameSaveData data)
        {
            if (data == null) return;
            data.equippedWeaponId = equippedWeaponId;
            data.equippedArmourId = equippedArmourId;
            data.unlockedWeaponIds = unlockedWeaponIds.ToArray();
            data.unlockedArmourIds = unlockedArmourIds.ToArray();
            data.weaponUpgrades = CloneWeaponUpgrades();
            data.armourUpgrades = CloneArmourUpgrades();
        }

        public void Restore(GameSaveData data)
        {
            EnsureCollections();
            unlockedWeaponIds.Clear();
            unlockedArmourIds.Clear();
            weaponUpgrades.Clear();
            armourUpgrades.Clear();

            if (data != null && data.unlockedWeaponIds != null)
            {
                for (int index = 0; index < data.unlockedWeaponIds.Length; index++)
                {
                    string id = data.unlockedWeaponIds[index];
                    if (FindWeapon(id) != null && !unlockedWeaponIds.Contains(id))
                        unlockedWeaponIds.Add(id);
                }
            }
            if (data != null && data.unlockedArmourIds != null)
            {
                for (int index = 0; index < data.unlockedArmourIds.Length; index++)
                {
                    string id = data.unlockedArmourIds[index];
                    if (FindArmour(id) != null && !unlockedArmourIds.Contains(id))
                        unlockedArmourIds.Add(id);
                }
            }

            if (startingWeapon != null && !unlockedWeaponIds.Contains(startingWeapon.WeaponId))
                unlockedWeaponIds.Add(startingWeapon.WeaponId);
            if (startingArmour != null && !unlockedArmourIds.Contains(startingArmour.ArmourId))
                unlockedArmourIds.Add(startingArmour.ArmourId);

            if (data != null && data.weaponUpgrades != null)
            {
                for (int index = 0; index < data.weaponUpgrades.Length; index++)
                {
                    WeaponUpgradeSaveData saved = data.weaponUpgrades[index];
                    if (saved == null || !IsWeaponUnlocked(saved.weaponId)) continue;
                    weaponUpgrades.Add(new WeaponUpgradeSaveData
                    {
                        weaponId = saved.weaponId,
                        level = Mathf.Clamp(saved.level, 0, MaximumWeaponUpgradeLevel)
                    });
                }
            }

            if (data != null && data.armourUpgrades != null)
            {
                for (int index = 0; index < data.armourUpgrades.Length; index++)
                {
                    ArmourUpgradeSaveData saved = data.armourUpgrades[index];
                    ArmourDefinition definition = saved != null ? FindArmour(saved.armourId) : null;
                    if (saved == null || definition == null || !IsArmourUnlocked(saved.armourId)) continue;
                    armourUpgrades.Add(new ArmourUpgradeSaveData
                    {
                        armourId = saved.armourId,
                        level = Mathf.Clamp(saved.level, 0, definition.MaximumUpgradeLevel)
                    });
                }
            }

            string savedWeaponId = data != null ? data.equippedWeaponId : null;
            equippedWeaponId = FindWeapon(savedWeaponId) != null && IsWeaponUnlocked(savedWeaponId)
                ? savedWeaponId : startingWeapon != null ? startingWeapon.WeaponId : string.Empty;

            string savedArmourId = data != null ? data.equippedArmourId : null;
            equippedArmourId = FindArmour(savedArmourId) != null && IsArmourUnlocked(savedArmourId)
                ? savedArmourId : startingArmour != null ? startingArmour.ArmourId : string.Empty;

            ApplyEquipment();
            EquipmentChanged?.Invoke();
        }

        private void ApplyEquipment()
        {
            WeaponDefinition weapon = FindWeapon(equippedWeaponId);
            if (weapon != null && combatController != null)
            {
                combatController.EquipWeapon(weapon);
                combatController.SetWeaponUpgradeMultiplier(
                    1f + GetWeaponUpgradeLevel(equippedWeaponId) * 0.08f);
            }

            ArmourDefinition armour = FindArmour(equippedArmourId);
            if (health == null) return;
            if (armour == null)
            {
                health.SetEquipmentDamageMultiplier(1f);
                health.SetEquipmentHealthBonus(0f);
                return;
            }

            int level = GetArmourUpgradeLevel(equippedArmourId);
            float reduction = armour.DamageReduction + level * armour.DamageReductionPerUpgrade;
            health.SetEquipmentDamageMultiplier(1f - Mathf.Clamp(reduction, 0f, 0.65f));
            health.SetEquipmentHealthBonus(armour.MaximumHealthBonus + level * armour.HealthPerUpgrade);
        }

        private bool TrySpendCurrency(int amount)
        {
            return amount <= 0 || (inventory != null && inventory.TrySpendCurrency(amount));
        }

        private int GetWeaponUpgradeLevel(string id)
        {
            for (int index = 0; index < weaponUpgrades.Count; index++)
                if (weaponUpgrades[index] != null && weaponUpgrades[index].weaponId == id)
                    return weaponUpgrades[index].level;
            return 0;
        }

        private int GetArmourUpgradeLevel(string id)
        {
            for (int index = 0; index < armourUpgrades.Count; index++)
                if (armourUpgrades[index] != null && armourUpgrades[index].armourId == id)
                    return armourUpgrades[index].level;
            return 0;
        }

        private void SetWeaponUpgradeLevel(string id, int level)
        {
            for (int index = 0; index < weaponUpgrades.Count; index++)
            {
                if (weaponUpgrades[index] != null && weaponUpgrades[index].weaponId == id)
                {
                    weaponUpgrades[index].level = level;
                    return;
                }
            }
            weaponUpgrades.Add(new WeaponUpgradeSaveData { weaponId = id, level = level });
        }

        private void SetArmourUpgradeLevel(string id, int level)
        {
            for (int index = 0; index < armourUpgrades.Count; index++)
            {
                if (armourUpgrades[index] != null && armourUpgrades[index].armourId == id)
                {
                    armourUpgrades[index].level = level;
                    return;
                }
            }
            armourUpgrades.Add(new ArmourUpgradeSaveData { armourId = id, level = level });
        }

        private WeaponUpgradeSaveData[] CloneWeaponUpgrades()
        {
            var result = new WeaponUpgradeSaveData[weaponUpgrades.Count];
            for (int index = 0; index < weaponUpgrades.Count; index++)
            {
                WeaponUpgradeSaveData state = weaponUpgrades[index];
                result[index] = state == null ? null :
                    new WeaponUpgradeSaveData { weaponId = state.weaponId, level = state.level };
            }
            return result;
        }

        private ArmourUpgradeSaveData[] CloneArmourUpgrades()
        {
            var result = new ArmourUpgradeSaveData[armourUpgrades.Count];
            for (int index = 0; index < armourUpgrades.Count; index++)
            {
                ArmourUpgradeSaveData state = armourUpgrades[index];
                result[index] = state == null ? null :
                    new ArmourUpgradeSaveData { armourId = state.armourId, level = state.level };
            }
            return result;
        }

        private WeaponDefinition FindWeapon(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            if (startingWeapon != null && startingWeapon.WeaponId == id) return startingWeapon;
            if (weaponCatalogue == null) return null;
            for (int index = 0; index < weaponCatalogue.Length; index++)
                if (weaponCatalogue[index] != null && weaponCatalogue[index].WeaponId == id)
                    return weaponCatalogue[index];
            return null;
        }

        private ArmourDefinition FindArmour(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || armourCatalogue == null) return null;
            for (int index = 0; index < armourCatalogue.Length; index++)
                if (armourCatalogue[index] != null && armourCatalogue[index].ArmourId == id)
                    return armourCatalogue[index];
            return null;
        }

        private void EnsureCollections()
        {
            if (unlockedWeaponIds == null) unlockedWeaponIds = new List<string>();
            if (unlockedArmourIds == null) unlockedArmourIds = new List<string>();
            if (weaponUpgrades == null) weaponUpgrades = new List<WeaponUpgradeSaveData>();
            if (armourUpgrades == null) armourUpgrades = new List<ArmourUpgradeSaveData>();
        }
    }
}