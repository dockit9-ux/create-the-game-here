using Godot;

namespace EchoesOfTheRift.Systems;

public partial class InventoryService : Node
{
    public static InventoryService Instance { get; private set; } = null!;
    public event Action? InventoryChanged;
    public Dictionary<string, int> Items { get; set; } = new();
    public int Capacity { get; set; } = 60;
    public const int MaxStack = 99;

    private static readonly Dictionary<string, Recipe> Recipes = new()
    {
        ["field_tonic"] = new("health_potion", 1, new() { ["herb"] = 2 }),
        ["rift_elixir"] = new("energy_potion", 1, new() { ["rift_shard"] = 2, ["herb"] = 1 }),
        ["iron_blade"] = new("iron_blade", 1, new() { ["iron_ore"] = 4, ["rift_shard"] = 1 })
    };

    public override void _EnterTree() => Instance = this;
    public int Count(string itemId) => Items.GetValueOrDefault(itemId);

    private int UsedSlots()
    {
        int slots = 0;
        foreach (int count in Items.Values) slots += (int)Math.Ceiling(count / (double)MaxStack);
        return slots;
    }

    public bool AddItem(string itemId, int quantity = 1)
    {
        if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0) return false;
        int additional = (int)Math.Ceiling((Count(itemId) + quantity) / (double)MaxStack)
                       - (int)Math.Ceiling(Count(itemId) / (double)MaxStack);
        if (UsedSlots() + additional > Capacity) return false;
        Items[itemId] = Count(itemId) + quantity;
        Changed();
        return true;
    }

    public bool RemoveItem(string itemId, int quantity = 1)
    {
        if (quantity <= 0 || Count(itemId) < quantity) return false;
        int remaining = Count(itemId) - quantity;
        if (remaining == 0) Items.Remove(itemId);
        else Items[itemId] = remaining;
        Changed();
        return true;
    }

    public bool Craft(string recipeId)
    {
        if (!Recipes.TryGetValue(recipeId, out Recipe? recipe)) return false;
        foreach ((string item, int quantity) in recipe.Ingredients)
            if (Count(item) < quantity) return false;
        int additional = (int)Math.Ceiling((Count(recipe.Result) + recipe.Quantity) / (double)MaxStack)
                       - (int)Math.Ceiling(Count(recipe.Result) / (double)MaxStack);
        if (UsedSlots() + additional > Capacity) return false;
        foreach ((string item, int quantity) in recipe.Ingredients)
        {
            int remaining = Count(item) - quantity;
            if (remaining == 0) Items.Remove(item);
            else Items[item] = remaining;
        }
        Items[recipe.Result] = Count(recipe.Result) + recipe.Quantity;
        Changed();
        return true;
    }

    public bool Consume(string itemId)
    {
        if (Count(itemId) < 1) return false;
        GameState state = GameState.Instance;
        if (itemId == "health_potion")
        {
            if (state.Health >= state.MaxHealth) return false;
            state.Heal(45);
        }
        else if (itemId == "energy_potion")
        {
            if (state.Energy >= state.MaxEnergy) return false;
            state.RestoreEnergy(40);
        }
        else return false;
        return RemoveItem(itemId, 1);
    }

    public bool Buy(string itemId, int price, int quantity = 1)
    {
        GameState state = GameState.Instance;
        if (price < 0 || quantity <= 0 || state.Currency < price * quantity) return false;
        int before = state.Currency;
        state.Currency -= price * quantity;
        if (AddItem(itemId, quantity)) return true;
        state.Currency = before;
        state.EmitSignal(GameState.SignalName.StateChanged);
        return false;
    }

    public void AddCurrency(int amount)
    {
        GameState.Instance.Currency = Math.Max(0, GameState.Instance.Currency + amount);
        GameState.Instance.EmitSignal(GameState.SignalName.StateChanged);
        SaveService.Instance.RequestAutosave();
    }

    public InventorySnapshot Capture() => new() { Items = new(Items), Capacity = Capacity };

    public void Restore(InventorySnapshot snapshot)
    {
        Items = new(snapshot.Items ?? new());
        Capacity = Math.Clamp(snapshot.Capacity, 10, 500);
        InventoryChanged?.Invoke();
    }

    private void Changed()
    {
        InventoryChanged?.Invoke();
        SaveService.Instance.RequestAutosave();
    }
    private sealed record Recipe(string Result, int Quantity, Dictionary<string, int> Ingredients);
}

public sealed class InventorySnapshot
{
    public Dictionary<string, int>? Items { get; set; } = new();
    public int Capacity { get; set; } = 60;
}
