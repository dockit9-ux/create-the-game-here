using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Godot C# port of CraftingRecipeDefinition, CraftingStationInteractable and
/// PlayerCraftingController. Recipes remain data-driven through GameCatalog.
/// The panel is touch-friendly and pauses gameplay without pausing its own UI.
/// </summary>
public partial class CraftingService : Node
{
    public static CraftingService Instance { get; private set; } = null!;

    public bool IsOpen { get; private set; }
    public string StatusMessage => _statusMessage;
    public event Action<bool>? StationVisibilityChanged;

    private CanvasLayer? _layer;
    private Control? _root;
    private VBoxContainer? _recipeList;
    private Label? _statusLabel;
    private Label? _currencyLabel;
    private bool _previousPaused;
    private string _statusMessage = "";

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Process(double delta)
    {
        if (IsOpen && Input.IsActionJustPressed("ui_cancel"))
            CloseStation();
    }

    public bool CanCraft(string recipeId, out string reason)
    {
        reason = "";
        if (!GameCatalog.Recipes.TryGetValue(recipeId, out CraftingRecipe? recipe))
        {
            reason = Local("الوصفة غير معروفة.", "Unknown recipe.");
            return false;
        }

        InventoryService inventory = InventoryService.Instance;
        if (GameState.Instance.Currency < recipe.CurrencyCost)
        {
            reason = Local("العملات غير كافية.", "Not enough currency.");
            return false;
        }

        foreach (CraftingIngredient ingredient in recipe.Ingredients)
        {
            string itemId = GameCatalog.NormalizeItemId(ingredient.ItemId);
            int required = Math.Max(1, ingredient.Quantity);
            int owned = inventory.Count(itemId);
            if (owned < required)
            {
                ItemDefinition? item = GameCatalog.Items.GetValueOrDefault(itemId);
                string itemName = item is null ? itemId : Display(item.NameAr, item.NameEn);
                reason = Local("ينقصك ", "Missing ") + itemName + $" ({owned}/{required}).";
                return false;
            }
        }

        if (!inventory.CanAddItem(recipe.OutputItemId, Math.Max(1, recipe.OutputQuantity)))
        {
            reason = Local("الحقيبة ممتلئة.", "Inventory is full.");
            return false;
        }
        return true;
    }

    public bool TryCraft(string recipeId)
    {
        // Crafting must happen through an active station session, not from arbitrary callers.
        if (!IsOpen) return false;
        if (!CanCraft(recipeId, out string reason))
        {
            SetStatus(reason);
            return false;
        }

        if (!InventoryService.Instance.Craft(recipeId))
        {
            SetStatus(Local("تعذر إكمال الصنعة؛ لم تُستهلك المواد.", "Crafting failed; no ingredients were consumed."));
            return false;
        }

        CraftingRecipe recipe = GameCatalog.Recipes[recipeId];
        SaveService.Instance.RequestAutosave();
        SetStatus(Local("تم صنع ", "Crafted ") + Display(recipe.NameAr, recipe.NameEn) + ".");
        RefreshRecipes();
        return true;
    }

    public bool OpenStation()
    {
        if (IsOpen || GetTree().Paused || ShopService.Instance.IsOpen)
            return false;

        _previousPaused = GetTree().Paused;
        IsOpen = true;
        GetTree().Paused = true;
        BuildInterface();
        StationVisibilityChanged?.Invoke(true);
        return true;
    }

    public void CloseStation()
    {
        if (!IsOpen) return;
        IsOpen = false;
        GetTree().Paused = _previousPaused;
        if (_layer is not null && GodotObject.IsInstanceValid(_layer))
            _layer.QueueFree();
        _layer = null;
        _root = null;
        _recipeList = null;
        _statusLabel = null;
        _currencyLabel = null;
        StationVisibilityChanged?.Invoke(false);
    }

    private void BuildInterface()
    {
        _layer = new CanvasLayer { Name = "CraftingStationLayer", ProcessMode = ProcessModeEnum.Always, Layer = 30 };
        AddChild(_layer);

        _root = new Control { Name = "CraftingRoot", ProcessMode = ProcessModeEnum.Always };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(_root);

        var shade = new ColorRect { Color = new Color(0.015f, 0.025f, 0.04f, 0.86f), MouseFilter = Control.MouseFilterEnum.Stop };
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(shade);

        var panel = new PanelContainer { Name = "CraftingPanel", ProcessMode = ProcessModeEnum.Always };
        panel.AnchorLeft = 0.10f; panel.AnchorTop = 0.08f; panel.AnchorRight = 0.90f; panel.AnchorBottom = 0.92f;
        _root.AddChild(panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 22);
        margin.AddThemeConstantOverride("margin_right", 22);
        margin.AddThemeConstantOverride("margin_top", 18);
        margin.AddThemeConstantOverride("margin_bottom", 18);
        panel.AddChild(margin);

        var layout = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        layout.AddThemeConstantOverride("separation", 12);
        margin.AddChild(layout);

        var header = new HBoxContainer();
        layout.AddChild(header);
        var title = new Label { Text = Local("طاولة الصنع", "Crafting Table"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size", 26);
        header.AddChild(title);
        var close = MakeButton(Local("إغلاق", "Close"));
        close.Pressed += CloseStation;
        header.AddChild(close);

        _currencyLabel = new Label();
        _currencyLabel.AddThemeFontSizeOverride("font_size", 17);
        layout.AddChild(_currencyLabel);

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        layout.AddChild(scroll);
        _recipeList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _recipeList.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_recipeList);

        _statusLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _statusLabel.AddThemeFontSizeOverride("font_size", 16);
        layout.AddChild(_statusLabel);

        LocaleService.Instance.ApplyDirection(_root);
        RefreshRecipes();
    }

    private void RefreshRecipes()
    {
        if (_recipeList is null || _currencyLabel is null) return;
        foreach (Node child in _recipeList.GetChildren())
        {
            _recipeList.RemoveChild(child);
            child.QueueFree();
        }

        _currencyLabel.Text = Local("العملات: ", "Currency: ") + GameState.Instance.Currency;
        foreach (CraftingRecipe recipe in GameCatalog.Recipes.Values.OrderBy(r => r.Id, StringComparer.Ordinal))
        {
            bool canCraft = CanCraft(recipe.Id, out string reason);
            ItemDefinition? output = GameCatalog.Items.GetValueOrDefault(GameCatalog.NormalizeItemId(recipe.OutputItemId));
            string outputName = output is null ? recipe.OutputItemId : Display(output.NameAr, output.NameEn);
            string ingredientSummary = string.Join("  •  ", recipe.Ingredients.Select(ingredient =>
            {
                string id = GameCatalog.NormalizeItemId(ingredient.ItemId);
                ItemDefinition? item = GameCatalog.Items.GetValueOrDefault(id);
                string name = item is null ? id : Display(item.NameAr, item.NameEn);
                return $"{name} × {ingredient.Quantity} ({InventoryService.Instance.Count(id)}/{ingredient.Quantity})";
            }));

            var card = new PanelContainer();
            _recipeList.AddChild(card);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 14);
            card.AddChild(row);
            var details = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            row.AddChild(details);
            var nameLabel = new Label { Text = Display(recipe.NameAr, recipe.NameEn) + "  →  " + outputName, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            nameLabel.AddThemeFontSizeOverride("font_size", 19);
            details.AddChild(nameLabel);
            details.AddChild(new Label { Text = ingredientSummary, AutowrapMode = TextServer.AutowrapMode.WordSmart });
            details.AddChild(new Label { Text = Local("تكلفة: ", "Cost: ") + recipe.CurrencyCost + (canCraft ? "" : " — " + reason), AutowrapMode = TextServer.AutowrapMode.WordSmart });

            var craftButton = MakeButton(Local("اصنع", "Craft"));
            craftButton.CustomMinimumSize = new Vector2(112, 54);
            craftButton.Disabled = !canCraft;
            craftButton.Pressed += () => TryCraft(recipe.Id);
            row.AddChild(craftButton);
        }

        if (_statusLabel is not null)
            _statusLabel.Text = _statusMessage;
        if (_root is not null)
            LocaleService.Instance.ApplyDirection(_root);
    }

    private void SetStatus(string message)
    {
        _statusMessage = message;
        if (_statusLabel is not null) _statusLabel.Text = message;
        if (_currencyLabel is not null) _currencyLabel.Text = Local("العملات: ", "Currency: ") + GameState.Instance.Currency;
        RefreshRecipes();
    }

    private static Button MakeButton(string text)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(100, 48), FocusMode = Control.FocusModeEnum.All };
        button.AddThemeFontSizeOverride("font_size", 17);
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
