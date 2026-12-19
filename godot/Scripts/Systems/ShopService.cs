using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// C# migration of PlayerEquipmentShopController and ShopkeeperInteractable.
/// Keeps the original role-specific stock, prices, unlock/equip and upgrade flows.
/// </summary>
public partial class ShopService : Node
{
    public enum ShopRole { Blacksmith, Herbalist, Trader }

    public static ShopService Instance { get; private set; } = null!;
    public bool IsOpen { get; private set; }
    public ShopRole ActiveRole { get; private set; }
    public string ShopkeeperName { get; private set; } = "";
    public string StatusMessage => _statusMessage;

    private static readonly Dictionary<string, int> HerbalistPrices = new()
    {
        ["item.healing_herb"] = 18,
        ["item.greater_healing_herb"] = 42,
        ["item.rift_elixir"] = 58
    };
    private static readonly Dictionary<string, int> TraderPrices = new()
    {
        ["item.rift_shard"] = 20,
        ["item.iron_ore"] = 12,
        ["item.frost_essence"] = 26,
        ["item.ember_core"] = 30
    };

    private CanvasLayer? _layer;
    private Control? _root;
    private VBoxContainer? _content;
    private Label? _statusLabel;
    private Label? _currencyLabel;
    private bool _previousPaused;
    private string _statusMessage = "";

    public override void _EnterTree() => Instance = this;

    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;

    public override void _Process(double delta)
    {
        if (IsOpen && Input.IsActionJustPressed("ui_cancel"))
            CloseShop();
    }

    public bool OpenShop(string roleId, string arabicName, string englishName)
    {
        if (!Enum.TryParse(roleId, true, out ShopRole role))
            role = ShopRole.Blacksmith;
        return OpenShop(role, Display(arabicName, englishName));
    }

    public bool OpenShop(ShopRole role, string name)
    {
        if (IsOpen || GetTree().Paused || CraftingService.Instance.IsOpen)
            return false;

        ActiveRole = role;
        ShopkeeperName = string.IsNullOrWhiteSpace(name)
            ? Local("التاجر", "Shopkeeper") : name;
        int villageDiscount = RegionalVillageBenefits.GetTradeDiscountPercent(
            GameState.Instance.CurrentRegion);
        _statusMessage = villageDiscount > 0
            ? Local(
                $"لقد ساعدت هذه القرية. ستحصل على خصم {villageDiscount}% على بضائعها.",
                $"You helped this village. Its goods are now {villageDiscount}% cheaper.")
            : Local("مرحباً بك. اختر ما تحتاجه.", "Welcome. Choose what you need.");
        _previousPaused = GetTree().Paused;
        IsOpen = true;
        GetTree().Paused = true;
        BuildInterface();
        return true;
    }

    public void CloseShop()
    {
        if (!IsOpen) return;
        IsOpen = false;
        GetTree().Paused = _previousPaused;
        if (_layer is not null && GodotObject.IsInstanceValid(_layer))
            _layer.QueueFree();
        _layer = null;
        _root = null;
        _content = null;
        _statusLabel = null;
        _currencyLabel = null;
    }

    public int GetStockPrice(string itemId)
    {
        int basePrice = GetStockPrice(ActiveRole, itemId);
        return RegionalVillageBenefits.GetDiscountedPrice(
            basePrice, GameState.Instance.CurrentRegion);
    }

    public static int GetStockPrice(ShopRole role, string itemId)
    {
        string id = GameCatalog.NormalizeItemId(itemId);
        return role switch
        {
            ShopRole.Herbalist => HerbalistPrices.GetValueOrDefault(id, -1),
            ShopRole.Trader => TraderPrices.GetValueOrDefault(id, -1),
            _ => -1
        };
    }

    public bool CanPurchaseStockItem(string itemId, int price, out string reason)
    {
        reason = "";
        string id = GameCatalog.NormalizeItemId(itemId);
        if (!IsOpen || price < 0 || GetStockPrice(id) != price || !GameCatalog.Items.ContainsKey(id))
        {
            reason = Local("العنصر غير متاح.", "Item unavailable.");
            return false;
        }
        if (!InventoryService.Instance.CanAddItem(id, 1))
        {
            reason = Local("الحقيبة ممتلئة.", "Inventory is full.");
            return false;
        }
        if (GameState.Instance.Currency < price)
        {
            reason = Local("عملاتك غير كافية.", "Not enough currency.");
            return false;
        }
        return true;
    }

    public bool TryPurchaseStockItem(string itemId, int price)
    {
        if (!CanPurchaseStockItem(itemId, price, out string reason))
        {
            SetStatus(reason);
            return false;
        }
        string id = GameCatalog.NormalizeItemId(itemId);
        if (!InventoryService.Instance.Buy(id, price, 1))
        {
            SetStatus(Local("فشلت عملية الشراء؛ لم تُخصم العملات.", "Purchase failed; currency was not charged."));
            return false;
        }
        ItemDefinition item = GameCatalog.Items[id];
        Commit(Local("اشتريت: ", "Purchased: ") + Display(item.NameAr, item.NameEn));
        return true;
    }

    public bool TryPurchaseOrEquipWeapon(string weaponId)
    {
        if (!IsOpen || ActiveRole != ShopRole.Blacksmith) return false;
        string id = GameCatalog.NormalizeWeaponId(weaponId);
        if (!GameCatalog.Weapons.ContainsKey(id)) return false;
        bool unlocked = EquipmentService.Instance.IsWeaponUnlocked(id);
        bool success = unlocked
            ? EquipmentService.Instance.TryEquipWeapon(id)
            : EquipmentService.Instance.TryUnlockWeapon(id);
        Commit(success
            ? Local(unlocked ? "تم تجهيز السلاح." : "تم شراء السلاح.", unlocked ? "Weapon equipped." : "Weapon purchased.")
            : Local("تعذرت العملية. تحقق من العملات.", "Action failed. Check your currency."));
        return success;
    }

    public bool TryPurchaseOrEquipArmour(string armourId)
    {
        if (!IsOpen || ActiveRole != ShopRole.Blacksmith) return false;
        string id = GameCatalog.NormalizeArmourId(armourId);
        if (!GameCatalog.Armours.ContainsKey(id)) return false;
        bool unlocked = EquipmentService.Instance.IsArmourUnlocked(id);
        bool success = unlocked
            ? EquipmentService.Instance.TryEquipArmour(id)
            : EquipmentService.Instance.TryUnlockArmour(id);
        Commit(success
            ? Local(unlocked ? "تم تجهيز الدرع." : "تم شراء الدرع.", unlocked ? "Armour equipped." : "Armour purchased.")
            : Local("تعذرت العملية. تحقق من العملات.", "Action failed. Check your currency."));
        return success;
    }

    public bool TryUpgradeEquippedWeapon()
    {
        if (!IsOpen || ActiveRole != ShopRole.Blacksmith) return false;
        bool success = EquipmentService.Instance.TryUpgradeEquippedWeapon();
        Commit(success ? Local("تمت ترقية السلاح.", "Weapon upgraded.")
            : Local("تعذرت ترقية السلاح.", "Weapon upgrade failed."));
        return success;
    }

    public bool TryUpgradeEquippedArmour()
    {
        if (!IsOpen || ActiveRole != ShopRole.Blacksmith) return false;
        bool success = EquipmentService.Instance.TryUpgradeEquippedArmour();
        Commit(success ? Local("تمت ترقية الدرع.", "Armour upgraded.")
            : Local("تعذرت ترقية الدرع.", "Armour upgrade failed."));
        return success;
    }

    private void BuildInterface()
    {
        _layer = new CanvasLayer { Name = "EquipmentShopLayer", ProcessMode = ProcessModeEnum.Always, Layer = 31 };
        AddChild(_layer);
        _root = new Control { Name = "ShopRoot", ProcessMode = ProcessModeEnum.Always };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(_root);

        var shade = new ColorRect { Color = new Color(0.012f, 0.018f, 0.032f, 0.88f), MouseFilter = Control.MouseFilterEnum.Stop };
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(shade);

        var panel = new PanelContainer { Name = "ShopPanel", ProcessMode = ProcessModeEnum.Always };
        panel.AnchorLeft = .08f; panel.AnchorTop = .06f; panel.AnchorRight = .92f; panel.AnchorBottom = .94f;
        _root.AddChild(panel);
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 20);
        margin.AddThemeConstantOverride("margin_right", 20);
        margin.AddThemeConstantOverride("margin_top", 16);
        margin.AddThemeConstantOverride("margin_bottom", 16);
        panel.AddChild(margin);

        var layout = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        layout.AddThemeConstantOverride("separation", 10);
        margin.AddChild(layout);

        var header = new HBoxContainer();
        layout.AddChild(header);
        var title = new Label { Text = ShopkeeperName, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size", 25);
        header.AddChild(title);
        var close = MakeButton(Local("إغلاق", "Close"));
        close.Pressed += CloseShop;
        header.AddChild(close);

        _currencyLabel = new Label();
        _currencyLabel.AddThemeFontSizeOverride("font_size", 17);
        layout.AddChild(_currencyLabel);

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        layout.AddChild(scroll);
        _content = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _content.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_content);

        _statusLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _statusLabel.AddThemeFontSizeOverride("font_size", 16);
        layout.AddChild(_statusLabel);

        LocaleService.Instance.ApplyDirection(_root);
        RefreshContent();
    }

    private void RefreshContent()
    {
        if (_content is null || _currencyLabel is null) return;
        foreach (Node child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }

        _currencyLabel.Text = Local("عملاتك: ", "Your currency: ") + GameState.Instance.Currency;

        if (ActiveRole == ShopRole.Blacksmith)
            BuildBlacksmithRows();
        else
            BuildConsumableStockRows();

        if (_statusLabel is not null) _statusLabel.Text = _statusMessage;
        if (_root is not null) LocaleService.Instance.ApplyDirection(_root);
    }

    private void BuildBlacksmithRows()
    {
        AddSection(Local("الأسلحة", "Weapons"));
        foreach (WeaponDefinition weapon in GameCatalog.Weapons.Values.OrderBy(w => w.Id, StringComparer.Ordinal))
        {
            bool unlocked = EquipmentService.Instance.IsWeaponUnlocked(weapon.Id);
            string action = unlocked ? Local("تجهيز", "Equip") : Local("شراء", "Buy");
            int price = EquipmentService.Instance.GetWeaponUnlockPrice(weapon.Id);
            string detail = Local("الضرر الخفيف ", "Light damage ") + weapon.LightDamage.ToString("0.#") +
                Local(" • الثقيل ", " • heavy ") + weapon.HeavyDamage.ToString("0.#") +
                " • " + Local("السعر ", "Price ") + (unlocked ? "—" : price.ToString());
            AddActionRow(Display(weapon.NameAr, weapon.NameEn), detail, action,
                () => TryPurchaseOrEquipWeapon(weapon.Id), unlocked && GameState.Instance.EquippedWeapon == weapon.Id);
        }

        AddSection(Local("الدروع", "Armour"));
        foreach (ArmourDefinition armour in GameCatalog.Armours.Values.OrderBy(a => a.Id, StringComparer.Ordinal))
        {
            bool unlocked = EquipmentService.Instance.IsArmourUnlocked(armour.Id);
            string action = unlocked ? Local("تجهيز", "Equip") : Local("شراء", "Buy");
            int price = EquipmentService.Instance.GetArmourUnlockPrice(armour.Id);
            string detail = Local("تقليل الضرر ", "Damage reduction ") +
                (armour.DamageReduction * 100f).ToString("0") + "% • " +
                Local("السعر ", "Price ") + (unlocked ? "—" : price.ToString());
            AddActionRow(Display(armour.NameAr, armour.NameEn), detail, action,
                () => TryPurchaseOrEquipArmour(armour.Id), unlocked && GameState.Instance.EquippedArmour == armour.Id);
        }

        AddSection(Local("الترقيات", "Upgrades"));
        WeaponDefinition currentWeapon = GameCatalog.Weapons[GameCatalog.NormalizeWeaponId(GameState.Instance.EquippedWeapon)];
        ArmourDefinition currentArmour = GameCatalog.Armours[GameCatalog.NormalizeArmourId(GameState.Instance.EquippedArmour)];
        AddActionRow(Local("ترقية السلاح الحالي", "Upgrade equipped weapon"),
            currentWeapon.NameAr + " / " + currentWeapon.NameEn + " • " +
                Local("السعر: ", "Price: ") +
                EquipmentService.Instance.GetEquippedWeaponUpgradePrice(),
            Local("ترقية", "Upgrade"), () => TryUpgradeEquippedWeapon());
        AddActionRow(Local("ترقية الدرع الحالي", "Upgrade equipped armour"),
            currentArmour.NameAr + " / " + currentArmour.NameEn + " • " +
                Local("السعر: ", "Price: ") +
                EquipmentService.Instance.GetEquippedArmourUpgradePrice(),
            Local("ترقية", "Upgrade"), () => TryUpgradeEquippedArmour());
    }

    private void BuildConsumableStockRows()
    {
        Dictionary<string, int> stock = ActiveRole == ShopRole.Herbalist ? HerbalistPrices : TraderPrices;
        AddSection(ActiveRole == ShopRole.Herbalist ? Local("مستلزمات العلاج", "Herbalist supplies") : Local("بضائع التاجر", "Trader goods"));
        foreach (string itemId in stock.Keys.OrderBy(id => id, StringComparer.Ordinal))
        {
            ItemDefinition item = GameCatalog.Items[itemId];
            int owned = InventoryService.Instance.Count(itemId);
            int price = GetStockPrice(itemId);
            AddActionRow(Display(item.NameAr, item.NameEn),
                Local("المخزون: ", "Owned: ") + owned + " • " + Local("السعر: ", "Price: ") + price,
                Local("شراء", "Buy"), () => TryPurchaseStockItem(itemId, price));
        }
    }

    private void AddSection(string label)
    {
        var title = new Label { Text = label };
        title.AddThemeFontSizeOverride("font_size", 20);
        _content!.AddChild(title);
    }

    private void AddActionRow(string title, string detail, string action, Action callback, bool disabled = false)
    {
        var panel = new PanelContainer();
        _content!.AddChild(panel);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        panel.AddChild(row);
        var labels = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        labels.AddChild(new Label { Text = title, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        labels.AddChild(new Label { Text = detail, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        row.AddChild(labels);
        var button = MakeButton(action);
        button.Disabled = disabled;
        button.Pressed += callback;
        row.AddChild(button);
    }

    private void Commit(string message)
    {
        _statusMessage = message;
        bool saved = SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot);
        if (!saved)
            _statusMessage += " " + Local("تعذر حفظ العملية.", "Transaction could not be saved.");
        RefreshContent();
    }

    private void SetStatus(string message)
    {
        _statusMessage = message;
        RefreshContent();
    }

    private static Button MakeButton(string text)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(112, 48), FocusMode = Control.FocusModeEnum.All };
        button.AddThemeFontSizeOverride("font_size", 16);
        return button;
    }

    private static string Local(string ar, string en) => Display(ar, en);
    private static string Display(string ar, string en) => LocaleService.Instance.IsRtl ? ar : en;

    public override void _ExitTree()
    {
        if (IsOpen)
        {
            IsOpen = false;
            if (GetTree() is not null) GetTree().Paused = _previousPaused;
        }
    }
}
