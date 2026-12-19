using Godot;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Persistent consequences of defending a regional settlement. A protected
/// village becomes a safer trade hub and its local merchant grants a modest,
/// durable discount across consumables, weapons, armour and upgrades.
/// </summary>
public static class RegionalVillageBenefits
{
    public const int ProtectedVillageTradeDiscountPercent = 10;

    public static bool IsProtected(string regionId) =>
        WorldService.Instance is not null &&
        GodotObject.IsInstanceValid(WorldService.Instance) &&
        WorldService.Instance.HasPersistentFlag(
            RegionalActivityCatalog.VillageProtectedFlag(regionId));

    public static int GetTradeDiscountPercent(string regionId) =>
        IsProtected(regionId) ? ProtectedVillageTradeDiscountPercent : 0;

    public static int GetDiscountedPrice(int basePrice, string regionId)
    {
        if (basePrice < 0)
            return -1;
        if (basePrice == 0)
            return 0;

        int discountPercent = GetTradeDiscountPercent(regionId);
        if (discountPercent <= 0)
            return basePrice;

        long adjusted = (long)basePrice * (100 - discountPercent);
        return Math.Max(1, (int)(adjusted / 100));
    }
}
