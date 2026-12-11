using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Crafting;
using EchoesOfTheRift.Diagnostics;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Player;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.Settings;
using EchoesOfTheRift.UI;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Shops
{
    public enum ShopRole { Blacksmith, Herbalist, Trader }

    [DisallowMultipleComponent]
    public sealed class PlayerEquipmentShopController : MonoBehaviour
    {
        [SerializeField] private PlayerEquipment equipment;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private PlayerSaveController saveController;
        [SerializeField] private MobileTouchInput mobileInput;
        [SerializeField] private GameSettingsController settings;
        [SerializeField] private WorldMapController worldMap;
        [SerializeField] private PlayerCraftingController crafting;
        [SerializeField] private PlayerInventoryOverlay inventoryOverlay;
        [SerializeField] private PerformanceDiagnosticsOverlay diagnostics;
        [SerializeField] private ThirdPersonPlayerMotor motor;
        [SerializeField] private PlayerCombatController combat;
        [SerializeField] private PlayerAbilityCaster abilityCaster;
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private LockOnTargeting targetLock;

        private ShopRole activeRole;
        private string shopkeeperName;
        private bool isOpen;
        private float previousTimeScale = 1f;
        private bool motorWasEnabled;
        private bool combatWasEnabled;
        private bool abilityWasEnabled;
        private bool interactorWasEnabled;
        private bool targetLockWasEnabled;
        private bool settingsWasEnabled;
        private bool mapWasEnabled;
        private bool craftingWasEnabled;
        private bool inventoryOverlayWasEnabled;
        private bool diagnosticsWasEnabled;
        private Vector2 scrollPosition;
        private string statusMessage;
        private GUIStyle headingStyle;
        private GUIStyle detailStyle;

        private static readonly string[] HerbalistStock =
            { "item.healing_herb", "item.greater_healing_herb", "item.rift_elixir" };
        private static readonly string[] TraderStock =
            { "item.rift_shard", "item.iron_ore", "item.frost_essence", "item.ember_core" };

        public bool IsOpen => isOpen;
        public ShopRole ActiveRole => activeRole;
        public string ShopkeeperName => shopkeeperName ?? string.Empty;
        public string StatusMessage => statusMessage ?? string.Empty;
        public PlayerEquipment EquipmentData => equipment;
        public PlayerInventory InventoryData => inventory;
        public string[] StockItemIds => activeRole == ShopRole.Herbalist
            ? new[] { "item.healing_herb", "item.greater_healing_herb", "item.rift_elixir" }
            : activeRole == ShopRole.Trader
                ? new[] { "item.rift_shard", "item.iron_ore", "item.frost_essence", "item.ember_core" }
                : System.Array.Empty<string>();

        public int GetStockPrice(string itemId)
        {
            if (activeRole == ShopRole.Herbalist)
            {
                if (itemId == "item.healing_herb") return 18;
                if (itemId == "item.greater_healing_herb") return 42;
                if (itemId == "item.rift_elixir") return 58;
            }
            else if (activeRole == ShopRole.Trader)
            {
                if (itemId == "item.rift_shard") return 20;
                if (itemId == "item.iron_ore") return 12;
                if (itemId == "item.frost_essence") return 26;
                if (itemId == "item.ember_core") return 30;
            }
            return -1;
        }

        public bool CanPurchaseStockItem(string itemId, int price, out string reason)
        {
            reason = null;
            if (!isOpen || inventory == null || price < 0 || GetStockPrice(itemId) != price ||
                inventory.GetItemDefinition(itemId) == null)
            {
                reason = GameLocale.Text("العنصر غير متاح.", "Item unavailable.");
                return false;
            }
            if (!inventory.CanAddItem(itemId, 1))
            {
                reason = GameLocale.Text("الحقيبة ممتلئة.", "Inventory is full.");
                return false;
            }
            if (inventory.Currency < price)
            {
                reason = GameLocale.Text("عملاتك غير كافية.", "Not enough currency.");
                return false;
            }
            return true;
        }

        public bool TryPurchaseStockItem(string itemId, int price)
        {
            if (!CanPurchaseStockItem(itemId, price, out string reason))
            {
                statusMessage = reason;
                return false;
            }
            if (!inventory.TrySpendCurrency(price))
            {
                statusMessage = GameLocale.Text("تعذر خصم العملات.", "Currency transaction failed.");
                return false;
            }
            if (!inventory.TryAddItem(itemId, 1))
            {
                inventory.AddCurrency(price);
                statusMessage = GameLocale.Text("تعذرت إضافة العنصر؛ أُعيدت العملات.",
                    "Could not add item; currency was refunded.");
                return false;
            }
            InventoryItemDefinition item = inventory.GetItemDefinition(itemId);
            SaveAfterPurchase(GameLocale.Text("اشتريت: ", "Purchased: ") +
                (item != null ? item.DisplayName : itemId));
            return true;
        }

        public bool TryPurchaseOrEquipWeapon(string weaponId)
        {
            if (!isOpen || activeRole != ShopRole.Blacksmith || equipment == null) return false;
            WeaponDefinition weapon = equipment.GetWeaponDefinition(weaponId);
            if (weapon == null) return false;
            bool unlocked = equipment.IsWeaponUnlocked(weaponId);
            bool success = unlocked
                ? equipment.TryEquipWeapon(weaponId)
                : equipment.TryUnlockWeapon(weaponId);
            SaveAfterPurchase(success
                ? GameLocale.Text(unlocked ? "تم تجهيز السلاح." : "تم شراء السلاح.",
                    unlocked ? "Weapon equipped." : "Weapon purchased.")
                : GameLocale.Text("تعذرت العملية. تحقق من العملات أو حالة القتال.",
                    "Action failed. Check currency or combat state."));
            return success;
        }

        public bool TryPurchaseOrEquipArmour(string armourId)
        {
            if (!isOpen || activeRole != ShopRole.Blacksmith || equipment == null) return false;
            ArmourDefinition armour = equipment.GetArmourDefinition(armourId);
            if (armour == null) return false;
            bool unlocked = equipment.IsArmourUnlocked(armourId);
            bool success = unlocked
                ? equipment.TryEquipArmour(armourId)
                : equipment.TryUnlockArmour(armourId);
            SaveAfterPurchase(success
                ? GameLocale.Text(unlocked ? "تم تجهيز الدرع." : "تم شراء الدرع.",
                    unlocked ? "Armour equipped." : "Armour purchased.")
                : GameLocale.Text("تعذرت العملية. تحقق من العملات.",
                    "Action failed. Check your currency."));
            return success;
        }

        public bool TryUpgradeEquippedWeaponInShop()
        {
            if (!isOpen || activeRole != ShopRole.Blacksmith || equipment == null) return false;
            bool success = equipment.TryUpgradeEquippedWeapon();
            SaveAfterPurchase(success
                ? GameLocale.Text("تمت ترقية السلاح.", "Weapon upgraded.")
                : GameLocale.Text("تعذرت ترقية السلاح.", "Weapon upgrade failed."));
            return success;
        }

        public bool TryUpgradeEquippedArmourInShop()
        {
            if (!isOpen || activeRole != ShopRole.Blacksmith || equipment == null) return false;
            bool success = equipment.TryUpgradeEquippedArmour();
            SaveAfterPurchase(success
                ? GameLocale.Text("تمت ترقية الدرع.", "Armour upgraded.")
                : GameLocale.Text("تعذرت ترقية الدرع.", "Armour upgrade failed."));
            return success;
        }

        public void Configure(PlayerEquipment playerEquipment, PlayerInventory playerInventory,
            PlayerSaveController save, MobileTouchInput touch, GameSettingsController gameSettings,
            WorldMapController map, PlayerCraftingController craftingController,
            PlayerInventoryOverlay inventoryPanel, PerformanceDiagnosticsOverlay performance,
            ThirdPersonPlayerMotor playerMotor, PlayerCombatController playerCombat,
            PlayerAbilityCaster playerAbilities, PlayerInteractor playerInteractor,
            LockOnTargeting playerTargetLock)
        {
            equipment = playerEquipment;
            inventory = playerInventory;
            saveController = save;
            mobileInput = touch;
            settings = gameSettings;
            worldMap = map;
            crafting = craftingController;
            inventoryOverlay = inventoryPanel;
            diagnostics = performance;
            motor = playerMotor;
            combat = playerCombat;
            abilityCaster = playerAbilities;
            interactor = playerInteractor;
            targetLock = playerTargetLock;
        }

        private void Awake()
        {
            if (equipment == null) equipment = GetComponent<PlayerEquipment>();
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
            if (saveController == null) saveController = GetComponent<PlayerSaveController>();
            if (mobileInput == null) mobileInput = GetComponent<MobileTouchInput>();
            if (motor == null) motor = GetComponent<ThirdPersonPlayerMotor>();
            if (combat == null) combat = GetComponent<PlayerCombatController>();
            if (abilityCaster == null) abilityCaster = GetComponent<PlayerAbilityCaster>();
            if (interactor == null) interactor = GetComponent<PlayerInteractor>();
            if (targetLock == null) targetLock = GetComponent<LockOnTargeting>();
        }

        public bool OpenShop(ShopRole role, string name)
        {
            if (isOpen || equipment == null || inventory == null ||
                (settings != null && (settings.IsPaused || settings.IsSettingsOpen)) ||
                (worldMap != null && worldMap.IsOpen) ||
                (crafting != null && crafting.IsOpen) ||
                (inventoryOverlay != null && inventoryOverlay.IsOpen) ||
                (diagnostics != null && diagnostics.IsVisible))
                return false;

            activeRole = role;
            shopkeeperName = string.IsNullOrWhiteSpace(name)
                ? GameLocale.Text("تاجر", "Shopkeeper") : name;
            statusMessage = GameLocale.Text("مرحباً بك. اختر ما تحتاجه.", "Welcome. Choose what you need.");
            isOpen = true;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            CaptureAndDisableControls();
            mobileInput?.SetInputBlocked(true);
            return true;
        }

        public void CloseShop()
        {
            if (!isOpen) return;
            isOpen = false;
            Time.timeScale = previousTimeScale;
            mobileInput?.SetInputBlocked(false);
            RestoreControls();
        }

        private void CaptureAndDisableControls()
        {
            motorWasEnabled = motor != null && motor.enabled;
            combatWasEnabled = combat != null && combat.enabled;
            abilityWasEnabled = abilityCaster != null && abilityCaster.enabled;
            interactorWasEnabled = interactor != null && interactor.enabled;
            targetLockWasEnabled = targetLock != null && targetLock.enabled;
            settingsWasEnabled = settings != null && settings.enabled;
            mapWasEnabled = worldMap != null && worldMap.enabled;
            craftingWasEnabled = crafting != null && crafting.enabled;
            inventoryOverlayWasEnabled = inventoryOverlay != null && inventoryOverlay.enabled;
            diagnosticsWasEnabled = diagnostics != null && diagnostics.enabled;

            if (motor != null) motor.enabled = false;
            if (combat != null) combat.enabled = false;
            if (abilityCaster != null) abilityCaster.enabled = false;
            if (interactor != null) interactor.enabled = false;
            if (targetLock != null) targetLock.enabled = false;
            if (settings != null) settings.enabled = false;
            if (worldMap != null) worldMap.enabled = false;
            if (crafting != null) crafting.enabled = false;
            if (inventoryOverlay != null) inventoryOverlay.enabled = false;
            if (diagnostics != null) diagnostics.enabled = false;
        }

        private void RestoreControls()
        {
            if (motor != null) motor.enabled = motorWasEnabled;
            if (combat != null) combat.enabled = combatWasEnabled;
            if (abilityCaster != null) abilityCaster.enabled = abilityWasEnabled;
            if (interactor != null) interactor.enabled = interactorWasEnabled;
            if (targetLock != null) targetLock.enabled = targetLockWasEnabled;
            if (settings != null) settings.enabled = settingsWasEnabled;
            if (worldMap != null) worldMap.enabled = mapWasEnabled;
            if (crafting != null) crafting.enabled = craftingWasEnabled;
            if (inventoryOverlay != null) inventoryOverlay.enabled = inventoryOverlayWasEnabled;
            if (diagnostics != null) diagnostics.enabled = diagnosticsWasEnabled;
        }

        private void Update()
        {
            if (isOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                CloseShop();
        }

        private void OnDisable()
        {
            if (isOpen) CloseShop();
        }

        private void SaveAfterPurchase(string message)
        {
            statusMessage = message;
            if (saveController != null && !saveController.SaveNow(out string error))
                statusMessage += " " + GameLocale.Text("تعذر حفظ العملية: ", "Could not save transaction: ") + error;
        }

        private void BuyItem(string itemId, int price)
        {
            TryPurchaseStockItem(itemId, price);
        }


        private void OnGUI()
        {
            if (PremiumCraftingShopCanvasView.IsActive || !isOpen) return;
            EnsureStyles();
            GameLocale.ApplyTextAlignment(headingStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            GameLocale.ApplyTextAlignment(detailStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            Rect screenSafe = Screen.safeArea;
            Rect safe = new Rect(screenSafe.x, Screen.height - screenSafe.yMax,
                screenSafe.width, screenSafe.height);
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float width = Mathf.Min(620f, safe.width - 24f);
            float height = Mathf.Min(650f, safe.height - 24f);
            Rect panel = new Rect(safe.center.x - width * 0.5f,
                safe.center.y - height * 0.5f, width, height);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? panel.x + 102f : panel.x + 18f, panel.y + 12f, width - 120f, 34f),
                GameLocale.ForDisplay(shopkeeperName), headingStyle);
            if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? panel.x + 18f : panel.xMax - 94f, panel.y + 12f, 76f, 32f),
                GameLocale.ForDisplay(GameLocale.Text("إغلاق", "Close"))))
            {
                CloseShop();
                return;
            }

            GUI.Label(new Rect(panel.x + 18f, panel.y + 48f, width - 36f, 28f),
                GameLocale.ForDisplay(GameLocale.Text("عملاتك: ", "Your currency: ") + inventory.Currency), detailStyle);

            Rect view = new Rect(panel.x + 10f, panel.y + 80f, width - 20f, height - 138f);
            Rect content = new Rect(0f, 0f, view.width - 22f, 1000f);
            scrollPosition = GUI.BeginScrollView(view, scrollPosition, content);
            float y = 6f;

            if (activeRole == ShopRole.Blacksmith)
            {
                DrawSection(content, ref y, GameLocale.Text("الأسلحة", "Weapons"));
                WeaponDefinition[] weapons = equipment.WeaponCatalogue;
                for (int index = 0; index < weapons.Length; index++)
                {
                    WeaponDefinition weapon = weapons[index];
                    if (weapon == null) continue;
                    bool unlocked = equipment.IsWeaponUnlocked(weapon.WeaponId);
                    bool equipped = equipment.EquippedWeaponId == weapon.WeaponId;
                    string state = unlocked
                        ? equipped ? GameLocale.Text("مجهّز", "Equipped") : GameLocale.Text("مفتوح", "Unlocked")
                        : GameLocale.Text("السعر: ", "Cost: ") + weapon.UnlockCost;
                    DrawItemRow(content, ref y, WeaponName(weapon.Category), state,
                        !unlocked || !equipped,
                        !unlocked ? GameLocale.Text("شراء", "Buy") :
                            GameLocale.Text("تجهيز", "Equip"),
                        () => HandleWeapon(weapon, unlocked));
                }

                DrawSection(content, ref y, GameLocale.Text("الدروع", "Armour"));
                ArmourDefinition[] armours = equipment.ArmourCatalogue;
                for (int index = 0; index < armours.Length; index++)
                {
                    ArmourDefinition armour = armours[index];
                    if (armour == null) continue;
                    bool unlocked = equipment.IsArmourUnlocked(armour.ArmourId);
                    bool equipped = equipment.EquippedArmourId == armour.ArmourId;
                    string state = unlocked
                        ? equipped ? GameLocale.Text("مجهّز", "Equipped") : GameLocale.Text("مفتوح", "Unlocked")
                        : GameLocale.Text("السعر: ", "Cost: ") + armour.UnlockCost;
                    DrawItemRow(content, ref y, armour.DisplayName, state,
                        !unlocked || !equipped,
                        !unlocked ? GameLocale.Text("شراء", "Buy") :
                            GameLocale.Text("تجهيز", "Equip"),
                        () => HandleArmour(armour, unlocked));
                }

                DrawSection(content, ref y, GameLocale.Text("الترقيات", "Upgrades"));
                DrawUpgradeRows(content, ref y);
            }
            else if (activeRole == ShopRole.Herbalist)
            {
                DrawSection(content, ref y, GameLocale.Text("العلاجات", "Remedies"));
                DrawStockRow(content, ref y, "item.healing_herb", 18);
                DrawStockRow(content, ref y, "item.greater_healing_herb", 42);
                DrawStockRow(content, ref y, "item.rift_elixir", 58);
            }
            else
            {
                DrawSection(content, ref y, GameLocale.Text("الموارد", "Resources"));
                DrawStockRow(content, ref y, "item.rift_shard", 20);
                DrawStockRow(content, ref y, "item.iron_ore", 12);
                DrawStockRow(content, ref y, "item.frost_essence", 26);
                DrawStockRow(content, ref y, "item.ember_core", 30);
            }

            GUI.EndScrollView();
            if (!string.IsNullOrEmpty(statusMessage))
                GUI.Label(new Rect(panel.x + 16f, panel.yMax - 48f, width - 32f, 34f),
                    GameLocale.ForDisplay(statusMessage), detailStyle);
        }

        private void HandleWeapon(WeaponDefinition weapon, bool alreadyUnlocked)
        {
            bool success;
            if (!alreadyUnlocked)
                success = equipment.TryUnlockWeapon(weapon.WeaponId);
            else
                success = equipment.TryEquipWeapon(weapon.WeaponId);
            SaveAfterPurchase(success
                ? GameLocale.Text("تم تحديث السلاح.", "Weapon updated.")
                : GameLocale.Text("تعذرت العملية. تحقق من العملات أو حالة القتال.", "Action failed. Check currency or combat state."));
        }

        private void HandleArmour(ArmourDefinition armour, bool alreadyUnlocked)
        {
            bool success = !alreadyUnlocked
                ? equipment.TryUnlockArmour(armour.ArmourId)
                : equipment.TryEquipArmour(armour.ArmourId);
            SaveAfterPurchase(success
                ? GameLocale.Text("تم تحديث الدرع.", "Armour updated.")
                : GameLocale.Text("تعذرت العملية. تحقق من العملات.", "Action failed. Check your currency."));
        }

        private void DrawUpgradeRows(Rect content, ref float y)
        {
            WeaponDefinition weapon = equipment.EquippedWeapon;
            if (weapon != null)
            {
                int level = equipment.EquippedWeaponUpgradeLevel;
                int cost = weapon.UpgradeCostBase * (level + 1);
                DrawItemRow(content, ref y,
                    GameLocale.Text("ترقية السلاح ", "Upgrade weapon ") + WeaponName(weapon.Category),
                    GameLocale.Text("المستوى ", "Level ") + level + "/5 • " +
                        GameLocale.Text("السعر ", "Cost ") + cost,
                    level < 5, GameLocale.Text("ترقية", "Upgrade"),
                    () => SaveAfterPurchase(equipment.TryUpgradeEquippedWeapon()
                        ? GameLocale.Text("تمت ترقية السلاح.", "Weapon upgraded.")
                        : GameLocale.Text("تعذرت الترقية.", "Upgrade failed.")));
            }

            ArmourDefinition armour = equipment.EquippedArmour;
            if (armour != null)
            {
                int level = equipment.EquippedArmourUpgradeLevel;
                int cost = armour.UpgradeCostBase * (level + 1);
                DrawItemRow(content, ref y,
                    GameLocale.Text("ترقية الدرع ", "Upgrade armour ") + armour.DisplayName,
                    GameLocale.Text("المستوى ", "Level ") + level + "/" + armour.MaximumUpgradeLevel +
                        " • " + GameLocale.Text("السعر ", "Cost ") + cost,
                    level < armour.MaximumUpgradeLevel, GameLocale.Text("ترقية", "Upgrade"),
                    () => SaveAfterPurchase(equipment.TryUpgradeEquippedArmour()
                        ? GameLocale.Text("تمت ترقية الدرع.", "Armour upgraded.")
                        : GameLocale.Text("تعذرت الترقية.", "Upgrade failed.")));
            }
        }

        private void DrawStockRow(Rect content, ref float y, string itemId, int price)
        {
            InventoryItemDefinition item = inventory.GetItemDefinition(itemId);
            if (item == null) return;
            DrawItemRow(content, ref y, item.DisplayName,
                GameLocale.Text("السعر: ", "Cost: ") + price, true,
                GameLocale.Text("شراء", "Buy"), () => BuyItem(itemId, price));
        }

        private void DrawSection(Rect content, ref float y, string text)
        {
            GUI.Label(new Rect(10f, y, content.width - 20f, 28f), GameLocale.ForDisplay(text), headingStyle);
            y += 32f;
        }

        private void DrawItemRow(Rect content, ref float y, string name, string details,
            bool actionAvailable, string actionLabel, System.Action action)
        {
            GUI.Box(new Rect(4f, y, content.width - 8f, 58f), GUIContent.none);
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? 150f : 14f, y + 5f, content.width - 176f, 24f), GameLocale.ForDisplay(name), detailStyle);
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? 150f : 14f, y + 29f, content.width - 176f, 22f), GameLocale.ForDisplay(details), detailStyle);
            GUI.enabled = actionAvailable;
            if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? 18f : content.width - 154f, y + 11f, 136f, 36f), GameLocale.ForDisplay(actionLabel)))
                action();
            GUI.enabled = true;
            y += 64f;
        }

        private string WeaponName(WeaponCategory category)
        {
            switch (category)
            {
                case WeaponCategory.DualBlades: return GameLocale.Text("نصلان", "Dual Blades");
                case WeaponCategory.Greatsword: return GameLocale.Text("سيف عظيم", "Greatsword");
                case WeaponCategory.Spear: return GameLocale.Text("رمح", "Spear");
                case WeaponCategory.Bow: return GameLocale.Text("قوس", "Bow");
                case WeaponCategory.EnergyWeapon: return GameLocale.Text("سلاح طاقة", "Energy Weapon");
                default: return GameLocale.Text("سيف", "Sword");
            }
        }

        private void EnsureStyles()
        {
            if (headingStyle != null) return;
            headingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 43, 13, 20),
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.88f, 0.92f, 1f) },
                wordWrap = true
            };
            detailStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 58, 10, 15),
                normal = { textColor = Color.white },
                wordWrap = true
            };
        }
    }
}