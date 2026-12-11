using UnityEngine;
using UnityEngine.UI;
using RTLTMPro;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Crafting;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Shops;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.UI
{
    /// <summary>
    /// Premium Canvas presentation for crafting stations and merchants.
    /// Gameplay controllers remain the authority for costs, transactions, saves and pause lifecycle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PremiumCraftingShopCanvasView : MonoBehaviour
    {
        public static bool IsActive { get; private set; }

        [SerializeField] private PlayerCraftingController crafting;
        [SerializeField] private PlayerEquipmentShopController shop;
        [SerializeField] private PlayerInventory inventory;

        private RectTransform safeArea;
        private CanvasGroup canvasGroup;
        private GameObject craftingPanelRoot;
        private GameObject shopPanelRoot;
        private RectTransform craftingContent;
        private RectTransform shopContent;
        private RTLTextMeshPro craftingSummary;
        private RTLTextMeshPro craftingStatus;
        private RTLTextMeshPro shopSummary;
        private RTLTextMeshPro shopStatus;
        private bool transactionInProgress;

        private void Awake()
        {
            ResolveReferences();
            PremiumCanvasUIFactory.CreateCanvas(transform,
                "EOTR Premium Commerce Canvas", 60,
                out safeArea, out canvasGroup);
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
            BuildCraftingPanel();
            BuildShopPanel();
            RefreshCrafting();
            RefreshShop();
        }

        private void OnEnable()
        {
            IsActive = true;
            Subscribe();
        }

        private void OnDisable()
        {
            IsActive = false;
            Unsubscribe();
        }

        public void Configure(PlayerCraftingController craftingController,
            PlayerEquipmentShopController shopController, PlayerInventory playerInventory)
        {
            Unsubscribe();
            crafting = craftingController;
            shop = shopController;
            inventory = playerInventory;
            Subscribe();
            RefreshCrafting();
            RefreshShop();
        }

        private void ResolveReferences()
        {
            if (crafting == null) crafting = FindFirstObjectByType<PlayerCraftingController>();
            if (shop == null) shop = FindFirstObjectByType<PlayerEquipmentShopController>();
            if (inventory == null) inventory = FindFirstObjectByType<PlayerInventory>();
        }

        private void Subscribe()
        {
            if (inventory != null) inventory.InventoryChanged += HandleInventoryChanged;
            if (shop != null && shop.EquipmentData != null)
                shop.EquipmentData.EquipmentChanged += HandleEquipmentChanged;
        }

        private void Unsubscribe()
        {
            if (inventory != null) inventory.InventoryChanged -= HandleInventoryChanged;
            if (shop != null && shop.EquipmentData != null)
                shop.EquipmentData.EquipmentChanged -= HandleEquipmentChanged;
        }

        private void HandleInventoryChanged()
        {
            if (transactionInProgress) return;
            if (craftingPanelRoot != null && craftingPanelRoot.activeInHierarchy)
                RefreshCrafting();
            if (shopPanelRoot != null && shopPanelRoot.activeInHierarchy)
                RefreshShop();
        }

        private void HandleEquipmentChanged()
        {
            if (transactionInProgress) return;
            if (shopPanelRoot != null && shopPanelRoot.activeInHierarchy)
                RefreshShop();
        }

        private void Update()
        {
            if (safeArea != null) PremiumCanvasUIFactory.ApplySafeArea(safeArea);
            bool craftingOpen = crafting != null && crafting.IsOpen;
            bool shopOpen = shop != null && shop.IsOpen;

            if (craftingPanelRoot != null && craftingPanelRoot.activeSelf != craftingOpen)
            {
                craftingPanelRoot.SetActive(craftingOpen);
                if (craftingOpen) RefreshCrafting();
            }

            if (shopPanelRoot != null && shopPanelRoot.activeSelf != shopOpen)
            {
                shopPanelRoot.SetActive(shopOpen);
                if (shopOpen) RefreshShop();
            }


        }

        private void BuildCraftingPanel()
        {
            craftingPanelRoot = BuildPanel(
                "Crafting Station Canvas Overlay",
                "طاولة الصنع", "CRAFTING",
                "حوّل الموارد إلى أدوات نافعة", "TURN RESOURCES INTO USEFUL ITEMS",
                CloseCrafting,
                out craftingContent, out craftingSummary, out craftingStatus);
        }

        private void BuildShopPanel()
        {
            shopPanelRoot = BuildPanel(
                "Merchant Canvas Overlay",
                "متجر أثيريا", "AETHERIA MERCHANT",
                "الأسلحة والدروع والموارد", "WEAPONS, ARMOUR AND RESOURCES",
                CloseShop,
                out shopContent, out shopSummary, out shopStatus);
        }

        private GameObject BuildPanel(string name, string titleArabic, string titleEnglish,
            string subtitleArabic, string subtitleEnglish, System.Action closeAction,
            out RectTransform contentRoot, out RTLTextMeshPro summaryText,
            out RTLTextMeshPro statusText)
        {
            RectTransform overlay = PremiumCanvasUIFactory.CreateRect(safeArea, name,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image shade = overlay.gameObject.AddComponent<Image>();
            shade.color = new Color(0.003f, 0.008f, 0.02f, 0.90f);
            shade.raycastTarget = true;

            Image panelImage = PremiumCanvasUIFactory.CreatePanel(overlay, name + " Glass Panel",
                new Vector2(0.10f, 0.06f), new Vector2(0.90f, 0.94f),
                Vector2.zero, Vector2.zero,
                new Color(0.035f, 0.055f, 0.105f, 0.99f), true, true);
            RectTransform panel = panelImage.rectTransform;

            PremiumCanvasUIFactory.CreateText(panel, name + " Title",
                titleArabic, titleEnglish,
                new Vector2(0.06f, 0.865f), new Vector2(0.76f, 0.965f),
                Vector2.zero, Vector2.zero, 29f,
                new Color(0.96f, 0.94f, 1f), TextAlignmentOptions.Center,
                FontStyles.Bold);
            PremiumCanvasUIFactory.CreateButton(panel, name + " Close",
                "إغلاق", "CLOSE",
                new Vector2(0.81f, 0.88f), new Vector2(0.96f, 0.96f),
                Vector2.zero, Vector2.zero, closeAction);

            PremiumCanvasUIFactory.CreateText(panel, name + " Subtitle",
                subtitleArabic, subtitleEnglish,
                new Vector2(0.06f, 0.805f), new Vector2(0.94f, 0.865f),
                Vector2.zero, Vector2.zero, 15f,
                new Color(0.75f, 0.81f, 0.93f), TextAlignmentOptions.Center);

            summaryText = PremiumCanvasUIFactory.CreateText(panel, name + " Summary",
                "", "", new Vector2(0.05f, 0.745f), new Vector2(0.95f, 0.80f),
                Vector2.zero, Vector2.zero, 16f,
                new Color(0.86f, 0.88f, 0.96f), TextAlignmentOptions.Center);

            RectTransform viewport = PremiumCanvasUIFactory.CreateRect(panel,
                name + " Scroll Viewport",
                new Vector2(0.045f, 0.15f), new Vector2(0.955f, 0.73f),
                Vector2.zero, Vector2.zero);
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0.015f, 0.025f, 0.05f, 0.22f);
            viewportImage.raycastTarget = true;
            Mask mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            contentRoot = PremiumCanvasUIFactory.CreateRect(viewport,
                name + " Scroll Content",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 1f));
            VerticalLayoutGroup layout = contentRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 12, 12);
            layout.spacing = 9f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = contentRoot.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = contentRoot;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.scrollSensitivity = 34f;

            statusText = PremiumCanvasUIFactory.CreateText(panel, name + " Status",
                "", "", new Vector2(0.05f, 0.055f), new Vector2(0.95f, 0.13f),
                Vector2.zero, Vector2.zero, 15f,
                new Color(0.9f, 0.83f, 1f), TextAlignmentOptions.Center);

            overlay.gameObject.SetActive(false);
            return overlay.gameObject;
        }

        private void RefreshCrafting()
        {
            if (craftingContent == null || (craftingPanelRoot != null && !craftingPanelRoot.activeInHierarchy)) return;
            ClearRows(craftingContent);

            if (crafting == null || inventory == null)
            {
                AddMessage(craftingContent,
                    PremiumCanvasUIFactory.Localized("بيانات التصنيع غير متاحة.",
                        "Crafting data is unavailable."));
                return;
            }

            if (craftingSummary != null)
                craftingSummary.text = PremiumCanvasUIFactory.Localized("العملات", "CURRENCY") +
                    "  " + inventory.Currency + "     •     " +
                    PremiumCanvasUIFactory.Localized("الموارد", "ITEM STACKS") +
                    "  " + inventory.Items.Count;

            if (craftingStatus != null) craftingStatus.text = crafting.StatusMessage;

            CraftingRecipeDefinition[] recipes = crafting.Recipes;
            int displayed = 0;
            for (int index = 0; index < recipes.Length; index++)
            {
                CraftingRecipeDefinition recipe = recipes[index];
                if (recipe == null) continue;

                bool canCraft = crafting.CanCraft(recipe, out string reason);
                RectTransform row = CreateRow(craftingContent,
                    "Crafting Recipe " + recipe.RecipeId, 148f,
                    new Color(0.075f, 0.105f, 0.18f, 0.96f));

                PremiumCanvasUIFactory.CreateText(row, "Recipe Name",
                    recipe.DisplayName, recipe.DisplayName,
                    new Vector2(0.04f, 0.68f), new Vector2(0.96f, 0.96f),
                    Vector2.zero, Vector2.zero, 20f,
                    Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

                string outputName = OutputName(recipe);
                PremiumCanvasUIFactory.CreateText(row, "Recipe Output",
                    PremiumCanvasUIFactory.Localized("الناتج: ", "OUTPUT: ") +
                        outputName + "  × " + recipe.OutputQuantity,
                    PremiumCanvasUIFactory.Localized("OUTPUT: ", "OUTPUT: ") +
                        outputName + "  × " + recipe.OutputQuantity,
                    new Vector2(0.04f, 0.42f), new Vector2(0.96f, 0.68f),
                    Vector2.zero, Vector2.zero, 16f,
                    new Color(0.84f, 0.88f, 0.96f), TextAlignmentOptions.Center);

                PremiumCanvasUIFactory.CreateText(row, "Recipe Ingredients",
                    IngredientSummary(recipe), IngredientSummary(recipe),
                    new Vector2(0.04f, 0.20f), new Vector2(0.96f, 0.44f),
                    Vector2.zero, Vector2.zero, 15f,
                    new Color(0.72f, 0.80f, 0.93f), TextAlignmentOptions.Center);

                Button craftButton = PremiumCanvasUIFactory.CreateButton(row, "Craft Recipe",
                    "اصنع • " + recipe.CurrencyCost, "CRAFT • " + recipe.CurrencyCost,
                    new Vector2(0.27f, 0.025f), new Vector2(0.73f, 0.19f),
                    Vector2.zero, Vector2.zero,
                    () => RunTransaction(() => { crafting.TryCraft(recipe); }, RefreshCrafting), true);
                craftButton.interactable = canCraft;

                if (!canCraft && craftingStatus != null && !string.IsNullOrEmpty(reason))
                    craftingStatus.text = reason;
                displayed++;
            }

            if (displayed == 0)
                AddMessage(craftingContent,
                    PremiumCanvasUIFactory.Localized("لا توجد وصفات متاحة.",
                        "No crafting recipes are available."));
        }

        private string IngredientSummary(CraftingRecipeDefinition recipe)
        {
            if (recipe == null || inventory == null) return string.Empty;
            CraftingIngredient[] ingredients = recipe.Ingredients;
            var parts = new System.Collections.Generic.List<string>(ingredients.Length);
            for (int index = 0; index < ingredients.Length; index++)
            {
                CraftingIngredient ingredient = ingredients[index];
                InventoryItemDefinition item = inventory.GetItemDefinition(ingredient.ItemId);
                string name = item != null ? item.DisplayName : ingredient.ItemId;
                parts.Add(name + "  " + inventory.Count(ingredient.ItemId) +
                    "/" + ingredient.Quantity);
            }
            return string.Join("   •   ", parts.ToArray());
        }

        private string OutputName(CraftingRecipeDefinition recipe)
        {
            InventoryItemDefinition item = recipe != null && inventory != null
                ? inventory.GetItemDefinition(recipe.OutputItemId) : null;
            return item != null ? item.DisplayName :
                (recipe != null ? recipe.OutputItemId : string.Empty);
        }

        private void RefreshShop()
        {
            if (shopContent == null || (shopPanelRoot != null && !shopPanelRoot.activeInHierarchy)) return;
            ClearRows(shopContent);

            if (shop == null || shop.InventoryData == null || shop.EquipmentData == null)
            {
                AddMessage(shopContent,
                    PremiumCanvasUIFactory.Localized("بيانات المتجر غير متاحة.",
                        "Merchant data is unavailable."));
                return;
            }

            if (shopSummary != null)
                shopSummary.text = PremiumCanvasUIFactory.Localized("العملات", "CURRENCY") +
                    "  " + shop.InventoryData.Currency + "     •     " +
                    shop.ShopkeeperName;

            if (shopStatus != null) shopStatus.text = shop.StatusMessage;

            switch (shop.ActiveRole)
            {
                case ShopRole.Blacksmith:
                    BuildWeaponRows();
                    BuildArmourRows();
                    BuildUpgradeRows();
                    break;
                case ShopRole.Herbalist:
                case ShopRole.Trader:
                    BuildStockRows();
                    break;
            }
        }

        private void BuildWeaponRows()
        {
            PlayerEquipment equipment = shop.EquipmentData;
            WeaponDefinition[] weapons = equipment.WeaponCatalogue;
            AddSection(shopContent,
                PremiumCanvasUIFactory.Localized("الأسلحة", "WEAPONS"));

            for (int index = 0; index < weapons.Length; index++)
            {
                WeaponDefinition weapon = weapons[index];
                if (weapon == null) continue;
                bool unlocked = equipment.IsWeaponUnlocked(weapon.WeaponId);
                bool equipped = equipment.EquippedWeaponId == weapon.WeaponId;
                bool canAct = unlocked
                    ? !equipped
                    : shop.InventoryData.Currency >= weapon.UnlockCost;
                string details = unlocked
                    ? PremiumCanvasUIFactory.Localized(equipped ? "مجهّز" : "مفتوح",
                        equipped ? "EQUIPPED" : "UNLOCKED")
                    : PremiumCanvasUIFactory.Localized("السعر: ", "PRICE: ") +
                        weapon.UnlockCost;
                AddShopItemRow(shopContent, weapon.WeaponId,
                    WeaponName(weapon.Category), details,
                    !unlocked ? PremiumCanvasUIFactory.Localized("شراء", "BUY") :
                        PremiumCanvasUIFactory.Localized("تجهيز", "EQUIP"),
                    canAct, () => RunTransaction(
                        () => { shop.TryPurchaseOrEquipWeapon(weapon.WeaponId); }, RefreshShop));
            }
        }

        private void BuildArmourRows()
        {
            PlayerEquipment equipment = shop.EquipmentData;
            ArmourDefinition[] armours = equipment.ArmourCatalogue;
            AddSection(shopContent,
                PremiumCanvasUIFactory.Localized("الدروع", "ARMOUR"));

            for (int index = 0; index < armours.Length; index++)
            {
                ArmourDefinition armour = armours[index];
                if (armour == null) continue;
                bool unlocked = equipment.IsArmourUnlocked(armour.ArmourId);
                bool equipped = equipment.EquippedArmourId == armour.ArmourId;
                bool canAct = unlocked
                    ? !equipped
                    : shop.InventoryData.Currency >= armour.UnlockCost;
                string details = unlocked
                    ? PremiumCanvasUIFactory.Localized(equipped ? "مجهّز" : "مفتوح",
                        equipped ? "EQUIPPED" : "UNLOCKED")
                    : PremiumCanvasUIFactory.Localized("السعر: ", "PRICE: ") +
                        armour.UnlockCost;
                AddShopItemRow(shopContent, armour.ArmourId,
                    armour.DisplayName, details,
                    !unlocked ? PremiumCanvasUIFactory.Localized("شراء", "BUY") :
                        PremiumCanvasUIFactory.Localized("تجهيز", "EQUIP"),
                    canAct, () => RunTransaction(
                        () => { shop.TryPurchaseOrEquipArmour(armour.ArmourId); }, RefreshShop));
            }
        }

        private void BuildUpgradeRows()
        {
            PlayerEquipment equipment = shop.EquipmentData;
            AddSection(shopContent,
                PremiumCanvasUIFactory.Localized("الترقيات", "UPGRADES"));

            WeaponDefinition weapon = equipment.EquippedWeapon;
            if (weapon != null)
            {
                int level = equipment.EquippedWeaponUpgradeLevel;
                int price = weapon.UpgradeCostBase * (level + 1);
                AddShopItemRow(shopContent, "weapon-upgrade",
                    PremiumCanvasUIFactory.Localized("ترقية السلاح", "WEAPON UPGRADE"),
                    PremiumCanvasUIFactory.Localized("المستوى ", "LEVEL ") +
                        level + "/5  •  " + PremiumCanvasUIFactory.Localized("السعر ", "PRICE ") + price,
                    PremiumCanvasUIFactory.Localized("ترقية", "UPGRADE"),
                    level < 5 && shop.InventoryData.Currency >= price,
                    () => RunTransaction(
                        () => { shop.TryUpgradeEquippedWeaponInShop(); }, RefreshShop));
            }

            ArmourDefinition armour = equipment.EquippedArmour;
            if (armour != null)
            {
                int level = equipment.EquippedArmourUpgradeLevel;
                int price = armour.UpgradeCostBase * (level + 1);
                AddShopItemRow(shopContent, "armour-upgrade",
                    PremiumCanvasUIFactory.Localized("ترقية الدرع", "ARMOUR UPGRADE"),
                    PremiumCanvasUIFactory.Localized("المستوى ", "LEVEL ") +
                        level + "/" + armour.MaximumUpgradeLevel + "  •  " +
                        PremiumCanvasUIFactory.Localized("السعر ", "PRICE ") + price,
                    PremiumCanvasUIFactory.Localized("ترقية", "UPGRADE"),
                    level < armour.MaximumUpgradeLevel && shop.InventoryData.Currency >= price,
                    () => RunTransaction(
                        () => { shop.TryUpgradeEquippedArmourInShop(); }, RefreshShop));
            }
        }

        private void BuildStockRows()
        {
            string[] itemIds = shop.StockItemIds;
            AddSection(shopContent, shop.ActiveRole == ShopRole.Herbalist
                ? PremiumCanvasUIFactory.Localized("العلاجات", "REMEDIES")
                : PremiumCanvasUIFactory.Localized("الموارد", "RESOURCES"));

            for (int index = 0; index < itemIds.Length; index++)
            {
                string itemId = itemIds[index];
                int price = shop.GetStockPrice(itemId);
                InventoryItemDefinition item = shop.InventoryData.GetItemDefinition(itemId);
                if (item == null) continue;
                bool available = shop.CanPurchaseStockItem(itemId, price, out string reason);
                AddShopItemRow(shopContent, itemId,
                    item.DisplayName, PremiumCanvasUIFactory.Localized("السعر: ", "PRICE: ") + price +
                        (available ? string.Empty : "  •  " + reason),
                    PremiumCanvasUIFactory.Localized("شراء", "BUY"),
                    available, () => RunTransaction(
                        () => { shop.TryPurchaseStockItem(itemId, price); }, RefreshShop));
            }
        }

        private void AddShopItemRow(Transform parent, string id, string name,
            string details, string buttonLabel, bool canAct, System.Action action)
        {
            RectTransform row = CreateRow(parent, "Merchant Item " + id, 112f,
                new Color(0.075f, 0.105f, 0.18f, 0.96f));
            float textMin = GameLocale.IsRightToLeft ? 0.32f : 0.035f;
            float textMax = GameLocale.IsRightToLeft ? 0.965f : 0.68f;
            PremiumCanvasUIFactory.CreateText(row, "Merchant Item Name",
                name, name,
                new Vector2(textMin, 0.55f), new Vector2(textMax, 0.95f),
                Vector2.zero, Vector2.zero, 18f, Color.white,
                TextAlignmentOptions.Center, FontStyles.Bold);
            PremiumCanvasUIFactory.CreateText(row, "Merchant Item Details",
                details, details,
                new Vector2(textMin, 0.08f), new Vector2(textMax, 0.55f),
                Vector2.zero, Vector2.zero, 15f,
                new Color(0.76f, 0.83f, 0.94f), TextAlignmentOptions.Center);
            Button actionButton = PremiumCanvasUIFactory.CreateButton(row,
                "Merchant Action " + id,
                buttonLabel, buttonLabel,
                GameLocale.IsRightToLeft ? new Vector2(0.03f, 0.18f) : new Vector2(0.72f, 0.18f),
                GameLocale.IsRightToLeft ? new Vector2(0.28f, 0.82f) : new Vector2(0.97f, 0.82f),
                Vector2.zero, Vector2.zero, action, true);
            actionButton.interactable = canAct;
        }

        private void AddSection(Transform parent, string title)
        {
            RectTransform row = CreateRow(parent, "Commerce Section", 48f,
                new Color(0.15f, 0.12f, 0.23f, 0.96f));
            PremiumCanvasUIFactory.CreateText(row, "Commerce Section Title",
                title, title,
                new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f),
                Vector2.zero, Vector2.zero, 20f,
                new Color(0.84f, 0.75f, 1f), TextAlignmentOptions.Center,
                FontStyles.Bold);
        }

        private void RunTransaction(System.Action action, System.Action refresh)
        {
            if (action == null || transactionInProgress) return;
            transactionInProgress = true;
            try
            {
                action();
            }
            finally
            {
                transactionInProgress = false;
                refresh?.Invoke();
            }
        }

        private void CloseCrafting()
        {
            crafting?.CloseStation();
            if (craftingPanelRoot != null) craftingPanelRoot.SetActive(false);
        }

        private void CloseShop()
        {
            shop?.CloseShop();
            if (shopPanelRoot != null) shopPanelRoot.SetActive(false);
        }

        private static string WeaponName(WeaponCategory category)
        {
            switch (category)
            {
                case WeaponCategory.DualBlades: return GameLocale.Text("نصلان", "DUAL BLADES");
                case WeaponCategory.Greatsword: return GameLocale.Text("سيف عظيم", "GREATSWORD");
                case WeaponCategory.Spear: return GameLocale.Text("رمح", "SPEAR");
                case WeaponCategory.Bow: return GameLocale.Text("قوس", "BOW");
                case WeaponCategory.EnergyWeapon: return GameLocale.Text("سلاح طاقة", "ENERGY WEAPON");
                default: return GameLocale.Text("سيف", "SWORD");
            }
        }

        private static RectTransform CreateRow(Transform parent, string name,
            float preferredHeight, Color color)
        {
            GameObject rowObject = new GameObject(name,
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            RectTransform row = rowObject.GetComponent<RectTransform>();
            row.SetParent(parent, false);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(0f, preferredHeight);
            Image image = rowObject.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            LayoutElement element = rowObject.GetComponent<LayoutElement>();
            element.minHeight = preferredHeight;
            element.preferredHeight = preferredHeight;
            element.flexibleHeight = 0f;
            return row;
        }

        private static void AddMessage(Transform parent, string message)
        {
            RectTransform row = CreateRow(parent, "Commerce Empty State", 100f,
                new Color(0.06f, 0.10f, 0.17f, 0.82f));
            PremiumCanvasUIFactory.CreateText(row, "Commerce Empty Message",
                message, message,
                new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.92f),
                Vector2.zero, Vector2.zero, 18f,
                new Color(0.87f, 0.90f, 0.96f), TextAlignmentOptions.Center);
        }

        private static void ClearRows(Transform content)
        {
            for (int index = content.childCount - 1; index >= 0; index--)
            {
                GameObject child = content.GetChild(index).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }
    }
}
