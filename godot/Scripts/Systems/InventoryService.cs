using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

public partial class InventoryService : Node
{
    public static InventoryService Instance { get; private set; } = null!;
    public event Action? InventoryChanged;
    public Dictionary<string, int> Items { get; set; } = new();
    public int Capacity { get; set; } = 60;

    public override void _EnterTree() => Instance = this;
    public int Count(string itemId) => Items.GetValueOrDefault(GameCatalog.NormalizeItemId(itemId));

    public int UsedSlots
    {
        get
        {
            int slots = 0;
            foreach ((string itemId, int quantity) in Items)
            {
                int stack = GameCatalog.Items.TryGetValue(itemId, out ItemDefinition? item)
                    ? item.MaximumStack : 99;
                slots += (int)Math.Ceiling(Math.Max(0, quantity) / (double)Math.Max(1, stack));
            }
            return slots;
        }
    }

    public bool CanAddItem(string itemId, int quantity = 1)
    {
        string id = GameCatalog.NormalizeItemId(itemId);
        if (quantity <= 0 || !GameCatalog.Items.ContainsKey(id)) return false;
        int stack = GameCatalog.Items[id].MaximumStack;
        int additional = (int)Math.Ceiling((Count(id) + quantity) / (double)stack)
                       - (int)Math.Ceiling(Count(id) / (double)stack);
        return UsedSlots + additional <= Capacity;
    }

    public bool AddItem(string itemId, int quantity = 1)
    {
        string id = GameCatalog.NormalizeItemId(itemId);
        if (!CanAddItem(id, quantity)) return false;
        Items[id] = Count(id) + quantity;
        Changed();
        return true;
    }

    public bool RemoveItem(string itemId, int quantity = 1)
    {
        string id = GameCatalog.NormalizeItemId(itemId);
        if (quantity <= 0 || Count(id) < quantity) return false;
        int remaining = Count(id) - quantity;
        if (remaining == 0) Items.Remove(id);
        else Items[id] = remaining;
        Changed();
        return true;
    }

    public bool TrySpendCurrency(int amount)
    {
        if (amount < 0 || GameState.Instance.Currency < amount) return false;
        GameState.Instance.Currency -= amount;
        GameState.Instance.EmitSignal(GameState.SignalName.StateChanged);
        SaveService.Instance.RequestAutosave();
        return true;
    }

    public bool Craft(string recipeId)
    {
        if (!GameCatalog.Recipes.TryGetValue(recipeId, out CraftingRecipe? recipe) ||
            GameState.Instance.Currency < recipe.CurrencyCost)
            return false;
        foreach (CraftingIngredient ingredient in recipe.Ingredients)
            if (Count(ingredient.ItemId) < ingredient.Quantity) return false;
        if (!CanAddItem(recipe.OutputItemId, recipe.OutputQuantity)) return false;

        // Validate every operation before committing any part of the transaction.
        foreach (CraftingIngredient ingredient in recipe.Ingredients)
        {
            int remaining = Count(ingredient.ItemId) - ingredient.Quantity;
            if (remaining == 0) Items.Remove(ingredient.ItemId);
            else Items[ingredient.ItemId] = remaining;
        }
        GameState.Instance.Currency -= recipe.CurrencyCost;
        Items[recipe.OutputItemId] = Count(recipe.OutputItemId) + recipe.OutputQuantity;
        Changed();
        GameState.Instance.EmitSignal(GameState.SignalName.StateChanged);
        return true;
    }

    public bool Consume(string itemId)
    {
        string id = GameCatalog.NormalizeItemId(itemId);
        if (Count(id) < 1 || !GameCatalog.Items.TryGetValue(id, out ItemDefinition? definition))
            return false;
        GameState state = GameState.Instance;
        if (definition.HealthRestoration <= 0 && definition.EnergyRestoration <= 0) return false;
        if (definition.HealthRestoration > 0 && state.Health >= state.MaxHealth &&
            (definition.EnergyRestoration <= 0 || state.Energy >= state.MaxEnergy))
            return false;
        if (definition.EnergyRestoration > 0 && state.Energy >= state.MaxEnergy &&
            (definition.HealthRestoration <= 0 || state.Health >= state.MaxHealth))
            return false;
        if (!RemoveItem(id, 1)) return false;
        state.Heal(definition.HealthRestoration);
        state.RestoreEnergy(definition.EnergyRestoration);
        return true;
    }

    public void AddCurrency(int amount)
    {
        if (amount == 0) return;
        long total = (long)GameState.Instance.Currency + amount;
        GameState.Instance.Currency = (int)Math.Clamp(total, 0L, int.MaxValue);
        GameState.Instance.EmitSignal(GameState.SignalName.StateChanged);
        SaveService.Instance.RequestAutosave();
    }

    public bool Buy(string itemId, int price, int quantity = 1)
    {
        if (price < 0 || quantity <= 0 ||
            !CanAddItem(itemId, quantity))
            return false;

        long totalPrice = (long)price * quantity;
        if (totalPrice > int.MaxValue || GameState.Instance.Currency < totalPrice)
            return false;

        GameState.Instance.Currency -= (int)totalPrice;
        bool added = AddItem(itemId, quantity);
        if (!added)
        {
            GameState.Instance.Currency = (int)Math.Min(
                int.MaxValue, (long)GameState.Instance.Currency + totalPrice);
            return false;
        }
        GameState.Instance.EmitSignal(GameState.SignalName.StateChanged);
        return true;
    }

    public InventorySnapshot Capture() => new()
    {
        Items = new(Items),
        Capacity = Capacity
    };

    public void Restore(InventorySnapshot snapshot)
    {
        Items.Clear();
        foreach ((string rawId, int quantity) in snapshot.Items ?? new())
        {
            string id = GameCatalog.NormalizeItemId(rawId);
            if (!GameCatalog.Items.ContainsKey(id) || quantity <= 0) continue;
            Items[id] = Items.GetValueOrDefault(id) + quantity;
        }
        Capacity = Math.Clamp(snapshot.Capacity, 10, 500);
        InventoryChanged?.Invoke();
    }

    public void RestoreLegacyStacks(IEnumerable<LegacyInventoryStack> stacks, IEnumerable<string>? oldItemIds)
    {
        Items.Clear();
        foreach (LegacyInventoryStack stack in stacks)
        {
            string id = GameCatalog.NormalizeItemId(stack.ItemId);
            if (!GameCatalog.Items.ContainsKey(id) || stack.Quantity <= 0) continue;
            Items[id] = Items.GetValueOrDefault(id) + stack.Quantity;
        }
        if (Items.Count == 0 && oldItemIds is not null)
        {
            foreach (string rawId in oldItemIds)
            {
                string id = GameCatalog.NormalizeItemId(rawId);
                if (GameCatalog.Items.ContainsKey(id))
                    Items[id] = Items.GetValueOrDefault(id) + 1;
            }
        }
        InventoryChanged?.Invoke();
    }

    private void Changed()
    {
        InventoryChanged?.Invoke();
        SaveService.Instance.RequestAutosave();
    }
}

public sealed class InventorySnapshot
{
    public Dictionary<string, int>? Items { get; set; } = new();
    public int Capacity { get; set; } = 60;
}

public sealed record LegacyInventoryStack(string ItemId, int Quantity);
