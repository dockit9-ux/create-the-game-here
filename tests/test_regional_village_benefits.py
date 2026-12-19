import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionalVillageBenefitTests(unittest.TestCase):
    def test_each_protected_village_unlocks_the_same_persistent_trade_discount(self):
        benefits = read("godot/Scripts/World/RegionalVillageBenefits.cs")
        events = read("godot/Scripts/World/RegionalActivityCatalog.cs")
        activity = read("godot/Scripts/World/RegionalWorldActivityInteractable.cs")
        quests = read("godot/Scripts/Core/GameCatalog.cs")
        for region in ("verdant_reach", "ember_scar", "frostveil",
                       "drowned_mire", "hollow_citadel"):
            self.assertIn(f'world.village_protected.{region}', quests)
            self.assertIn(f'["{region}"]', events)
        self.assertIn("VillageProtectedFlag(_definition.RegionId)", activity)
        self.assertIn("ProtectedVillageTradeDiscountPercent = 10", benefits)
        self.assertIn("VillageProtectedFlag(regionId)", benefits)
        self.assertIn("GetDiscountedPrice", benefits)

    def test_shop_prices_and_equipment_prices_use_one_shared_discount_calculation(self):
        benefits = read("godot/Scripts/World/RegionalVillageBenefits.cs")
        shop = read("godot/Scripts/Systems/ShopService.cs")
        equipment = read("godot/Scripts/Systems/EquipmentService.cs")
        self.assertIn("RegionalVillageBenefits.GetDiscountedPrice", shop)
        self.assertIn("RegionalVillageBenefits.GetDiscountedPrice", equipment)
        self.assertIn("GetWeaponUnlockPrice", equipment)
        self.assertIn("GetArmourUnlockPrice", equipment)
        self.assertIn("GetEquippedWeaponUpgradePrice", equipment)
        self.assertIn("GetEquippedArmourUpgradePrice", equipment)
        self.assertIn("price = GetStockPrice(itemId)", shop)
        self.assertIn("GetWeaponUnlockPrice(weapon.Id)", shop)
        self.assertIn("GetArmourUnlockPrice(armour.Id)", shop)

    def test_merchant_prompt_and_shop_greeting_explain_the_protected_village_favour(self):
        keeper = read("godot/Scripts/World/ShopkeeperInteractable.cs")
        shop = read("godot/Scripts/Systems/ShopService.cs")
        self.assertIn("Protected village:", keeper)
        self.assertIn("خصم", keeper)
        self.assertIn("You helped this village", shop)
        self.assertIn("لقد ساعدت هذه القرية", shop)

    def test_runtime_suite_checks_all_five_regions_and_each_shop_price_path(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        self.assertIn("allFiveVillageDiscounts", runner)
        self.assertIn("displayedHerbPrice", runner)
        self.assertIn("discountedSwordPrice", runner)
        self.assertIn("discountedArmourPrice", runner)
        self.assertIn("discountedWeaponUpgradePrice", runner)
        self.assertIn("discountedArmourUpgradePrice", runner)
        self.assertIn("defending_each_village_unlocks_a_persistent_ten_percent_local_merchant_and_blacksmith_discount",
                      runner)


if __name__ == "__main__":
    unittest.main()
