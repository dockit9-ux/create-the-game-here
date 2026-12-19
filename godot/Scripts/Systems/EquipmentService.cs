using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Systems;

public partial class EquipmentService : Node
{
    public static EquipmentService Instance { get; private set; } = null!;
    public event Action? EquipmentChanged;
    public HashSet<string> UnlockedWeapons { get; set; } = ["weapon.training_sword"];
    public HashSet<string> UnlockedArmours { get; set; } = ["armour.traveler"];
    public Dictionary<string, int> WeaponUpgrades { get; set; } = new();
    public Dictionary<string, int> ArmourUpgrades { get; set; } = new();

    public override void _EnterTree() => Instance = this;
    public float BonusMaximumHealth
    {
        get
        {
            string id = GameCatalog.NormalizeArmourId(GameState.Instance.EquippedArmour);
            if (!GameCatalog.Armours.TryGetValue(id, out ArmourDefinition? armour)) return 0;
            return armour.MaximumHealthBonus +
                ArmourUpgrades.GetValueOrDefault(id) * armour.HealthPerUpgrade;
        }
    }

    public bool IsWeaponUnlocked(string id) => UnlockedWeapons.Contains(GameCatalog.NormalizeWeaponId(id));
    public bool IsArmourUnlocked(string id) => UnlockedArmours.Contains(GameCatalog.NormalizeArmourId(id));

    public int GetWeaponUnlockPrice(string weaponId) =>
        GameCatalog.Weapons.TryGetValue(
            GameCatalog.NormalizeWeaponId(weaponId), out WeaponDefinition? weapon)
            ? RegionalVillageBenefits.GetDiscountedPrice(
                weapon.UnlockCost, GameState.Instance.CurrentRegion)
            : -1;

    public int GetArmourUnlockPrice(string armourId) =>
        GameCatalog.Armours.TryGetValue(
            GameCatalog.NormalizeArmourId(armourId), out ArmourDefinition? armour)
            ? RegionalVillageBenefits.GetDiscountedPrice(
                armour.UnlockCost, GameState.Instance.CurrentRegion)
            : -1;

    public int GetEquippedWeaponUpgradePrice()
    {
        string id = GameCatalog.NormalizeWeaponId(GameState.Instance.EquippedWeapon);
        if (!GameCatalog.Weapons.TryGetValue(id, out WeaponDefinition? weapon))
            return -1;
        int level = WeaponUpgrades.GetValueOrDefault(id);
        return level >= 5 ? -1 : RegionalVillageBenefits.GetDiscountedPrice(
            weapon.UpgradeCostBase * (level + 1), GameState.Instance.CurrentRegion);
    }

    public int GetEquippedArmourUpgradePrice()
    {
        string id = GameCatalog.NormalizeArmourId(GameState.Instance.EquippedArmour);
        if (!GameCatalog.Armours.TryGetValue(id, out ArmourDefinition? armour))
            return -1;
        int level = ArmourUpgrades.GetValueOrDefault(id);
        return level >= armour.MaximumUpgradeLevel ? -1 :
            RegionalVillageBenefits.GetDiscountedPrice(
                armour.UpgradeCostBase * (level + 1), GameState.Instance.CurrentRegion);
    }

    public bool TryUnlockWeapon(string weaponId)
    {
        string id = GameCatalog.NormalizeWeaponId(weaponId);
        if (!GameCatalog.Weapons.ContainsKey(id) || UnlockedWeapons.Contains(id))
            return false;
        int price = GetWeaponUnlockPrice(id);
        if (price < 0 || GameState.Instance.Currency < price)
            return false;
        GameState.Instance.Currency -= price;
        UnlockedWeapons.Add(id);
        Changed();
        return true;
    }

    public bool TryEquipWeapon(string weaponId)
    {
        string id = GameCatalog.NormalizeWeaponId(weaponId);
        if (!GameCatalog.Weapons.ContainsKey(id) || !UnlockedWeapons.Contains(id)) return false;
        GameState.Instance.EquippedWeapon = id;
        Changed();
        return true;
    }

    public bool TryUpgradeEquippedWeapon()
    {
        string id = GameState.Instance.EquippedWeapon;
        if (!GameCatalog.Weapons.TryGetValue(id, out WeaponDefinition? weapon) ||
            !UnlockedWeapons.Contains(id)) return false;
        int level = WeaponUpgrades.GetValueOrDefault(id);
        int cost = GetEquippedWeaponUpgradePrice();
        if (level >= 5 || cost < 0 || GameState.Instance.Currency < cost) return false;
        GameState.Instance.Currency -= cost;
        WeaponUpgrades[id] = level + 1;
        Changed();
        return true;
    }

    public bool TryUnlockArmour(string armourId)
    {
        string id = GameCatalog.NormalizeArmourId(armourId);
        if (!GameCatalog.Armours.ContainsKey(id) || UnlockedArmours.Contains(id))
            return false;
        int price = GetArmourUnlockPrice(id);
        if (price < 0 || GameState.Instance.Currency < price)
            return false;
        GameState.Instance.Currency -= price;
        UnlockedArmours.Add(id);
        Changed();
        return true;
    }

    public bool TryEquipArmour(string armourId)
    {
        string id = GameCatalog.NormalizeArmourId(armourId);
        if (!GameCatalog.Armours.ContainsKey(id) || !UnlockedArmours.Contains(id)) return false;
        GameState.Instance.EquippedArmour = id;
        GameState.Instance.RecalculateResourceMaximums();
        Changed();
        return true;
    }

    public bool TryUpgradeEquippedArmour()
    {
        string id = GameState.Instance.EquippedArmour;
        if (!GameCatalog.Armours.TryGetValue(id, out ArmourDefinition? armour) ||
            !UnlockedArmours.Contains(id)) return false;
        int level = ArmourUpgrades.GetValueOrDefault(id);
        int cost = GetEquippedArmourUpgradePrice();
        if (level >= armour.MaximumUpgradeLevel || cost < 0 ||
            GameState.Instance.Currency < cost) return false;
        GameState.Instance.Currency -= cost;
        ArmourUpgrades[id] = level + 1;
        GameState.Instance.RecalculateResourceMaximums();
        Changed();
        return true;
    }

    public float WeaponDamageMultiplier(string weaponId)
    {
        int level = WeaponUpgrades.GetValueOrDefault(GameCatalog.NormalizeWeaponId(weaponId));
        return 1f + level * .08f;
    }

    public float DamageTakenMultiplier
    {
        get
        {
            string id = GameCatalog.NormalizeArmourId(GameState.Instance.EquippedArmour);
            if (!GameCatalog.Armours.TryGetValue(id, out ArmourDefinition? armour)) return 1f;
            int level = ArmourUpgrades.GetValueOrDefault(id);
            float reduction = armour.DamageReduction + level * armour.DamageReductionPerUpgrade;
            return 1f - Math.Clamp(reduction, 0f, .65f);
        }
    }

    public EquipmentSnapshot Capture() => new()
    {
        UnlockedWeapons = UnlockedWeapons.ToArray(),
        UnlockedArmours = UnlockedArmours.ToArray(),
        WeaponUpgrades = new(WeaponUpgrades),
        ArmourUpgrades = new(ArmourUpgrades)
    };

    public void Restore(EquipmentSnapshot snapshot)
    {
        UnlockedWeapons = (snapshot.UnlockedWeapons ?? ["weapon.training_sword"])
            .Select(GameCatalog.NormalizeWeaponId).Where(GameCatalog.Weapons.ContainsKey).ToHashSet();
        UnlockedArmours = (snapshot.UnlockedArmours ?? ["armour.traveler"])
            .Select(GameCatalog.NormalizeArmourId).Where(GameCatalog.Armours.ContainsKey).ToHashSet();
        if (UnlockedWeapons.Count == 0) UnlockedWeapons.Add("weapon.training_sword");
        if (UnlockedArmours.Count == 0) UnlockedArmours.Add("armour.traveler");
        WeaponUpgrades = NormalizeUpgrades(snapshot.WeaponUpgrades, GameCatalog.Weapons.Keys, 5);
        ArmourUpgrades = NormalizeUpgrades(snapshot.ArmourUpgrades, GameCatalog.Armours.Keys, 5);
        Reapply();
    }

    public void RestoreLegacy(
        IEnumerable<string> unlockedWeapons,
        IEnumerable<string> unlockedArmours,
        IEnumerable<KeyValuePair<string, int>> weaponUpgrades,
        IEnumerable<KeyValuePair<string, int>> armourUpgrades)
    {
        Restore(new EquipmentSnapshot
        {
            UnlockedWeapons = unlockedWeapons.ToArray(),
            UnlockedArmours = unlockedArmours.ToArray(),
            WeaponUpgrades = weaponUpgrades.ToDictionary(p => p.Key, p => p.Value),
            ArmourUpgrades = armourUpgrades.ToDictionary(p => p.Key, p => p.Value)
        });
    }

    public void Reapply()
    {
        GameState state = GameState.Instance;
        state.EquippedWeapon = GameCatalog.NormalizeWeaponId(state.EquippedWeapon);
        if (!UnlockedWeapons.Contains(state.EquippedWeapon))
            state.EquippedWeapon = "weapon.training_sword";
        state.EquippedArmour = GameCatalog.NormalizeArmourId(state.EquippedArmour);
        if (!UnlockedArmours.Contains(state.EquippedArmour))
            state.EquippedArmour = "armour.traveler";
        state.RecalculateResourceMaximums();
        EquipmentChanged?.Invoke();
    }

    private static Dictionary<string, int> NormalizeUpgrades(
        Dictionary<string, int>? values, IEnumerable<string> validIds, int maxLevel)
    {
        HashSet<string> valid = validIds.ToHashSet();
        var result = new Dictionary<string, int>();
        foreach ((string rawId, int level) in values ?? new())
        {
            string id = GameCatalog.NormalizeWeaponId(rawId);
            id = GameCatalog.NormalizeArmourId(id);
            if (valid.Contains(id)) result[id] = Math.Clamp(level, 0, maxLevel);
        }
        return result;
    }

    private void Changed()
    {
        EquipmentChanged?.Invoke();
        GameState.Instance.EmitSignal(GameState.SignalName.StateChanged);
        SaveService.Instance.RequestAutosave();
    }
}

public sealed class EquipmentSnapshot
{
    public string[]? UnlockedWeapons { get; set; } = ["weapon.training_sword"];
    public string[]? UnlockedArmours { get; set; } = ["armour.traveler"];
    public Dictionary<string, int>? WeaponUpgrades { get; set; } = new();
    public Dictionary<string, int>? ArmourUpgrades { get; set; } = new();
}
