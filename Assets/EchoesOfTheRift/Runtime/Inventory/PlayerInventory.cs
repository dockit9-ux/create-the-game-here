using System;
using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.Inventory
{
    [Serializable]
    public sealed class InventoryStack
    {
        [SerializeField] private string itemId;
        [SerializeField, Min(1)] private int quantity = 1;
        public string ItemId => itemId;
        public int Quantity => quantity;
        public InventoryStack(string id, int count)
        {
            itemId = id;
            quantity = Mathf.Max(1, count);
        }
        public void SetQuantity(int value) { quantity = Mathf.Max(0, value); }
    }

    [DisallowMultipleComponent]
    public sealed class PlayerInventory : MonoBehaviour
    {
        [SerializeField] private InventoryItemDefinition[] itemCatalogue;
        [SerializeField, Min(1)] private int maximumSlots = 24;
        [SerializeField] private List<InventoryStack> items = new List<InventoryStack>();
        [SerializeField, Min(0)] private int currency;
        private CombatHealth health;
        private EnergyResource energy;

        public event Action InventoryChanged;
        public IReadOnlyList<InventoryStack> Items => items;
        public int Currency => currency;
        public int MaximumSlots => maximumSlots;
        public InventoryItemDefinition GetItemDefinition(string itemId) => FindDefinition(itemId);

        public bool CanAddItem(string itemId, int amount = 1)
        {
            InventoryItemDefinition definition = FindDefinition(itemId);
            if (definition == null || amount <= 0) return false;
            int remaining = amount;
            for (int index = 0; index < items.Count && remaining > 0; index++)
            {
                InventoryStack stack = items[index];
                if (stack == null || stack.ItemId != itemId || stack.Quantity >= definition.MaximumStack)
                    continue;
                remaining -= Mathf.Min(remaining, definition.MaximumStack - stack.Quantity);
            }
            if (remaining <= 0) return true;
            int newSlots = Mathf.CeilToInt(remaining / (float)definition.MaximumStack);
            return items.Count + newSlots <= maximumSlots;
        }

        private void Awake()
        {
            if (health == null) health = GetComponent<CombatHealth>();
            if (energy == null) energy = GetComponent<EnergyResource>();
            if (items == null) items = new List<InventoryStack>();
            maximumSlots = Mathf.Max(1, maximumSlots);
        }

        public void Configure(InventoryItemDefinition[] definitions,
            CombatHealth actorHealth, EnergyResource energyResource)
        {
            itemCatalogue = definitions;
            health = actorHealth;
            energy = energyResource;
        }

        public int Count(string itemId)
        {
            int total = 0;
            for (int index = 0; index < items.Count; index++)
                if (items[index] != null && items[index].ItemId == itemId)
                    total += items[index].Quantity;
            return total;
        }

        public bool TryAddItem(string itemId, int amount = 1)
        {
            if (!CanAddItem(itemId, amount)) return false;
            InventoryItemDefinition definition = FindDefinition(itemId);
            int remaining = amount;

            for (int index = 0; index < items.Count && remaining > 0; index++)
            {
                InventoryStack stack = items[index];
                if (stack == null || stack.ItemId != itemId || stack.Quantity >= definition.MaximumStack)
                    continue;
                int added = Mathf.Min(remaining, definition.MaximumStack - stack.Quantity);
                stack.SetQuantity(stack.Quantity + added);
                remaining -= added;
            }

            while (remaining > 0 && items.Count < maximumSlots)
            {
                int added = Mathf.Min(remaining, definition.MaximumStack);
                items.Add(new InventoryStack(itemId, added));
                remaining -= added;
            }

            InventoryChanged?.Invoke();
            return remaining == 0;
        }

        public bool TryRemoveItem(string itemId, int amount = 1)
        {
            if (amount <= 0 || Count(itemId) < amount) return false;
            int remaining = amount;
            for (int index = items.Count - 1; index >= 0 && remaining > 0; index--)
            {
                InventoryStack stack = items[index];
                if (stack == null || stack.ItemId != itemId) continue;
                int removed = Mathf.Min(remaining, stack.Quantity);
                stack.SetQuantity(stack.Quantity - removed);
                remaining -= removed;
                if (stack.Quantity <= 0) items.RemoveAt(index);
            }
            InventoryChanged?.Invoke();
            return remaining == 0;
        }

        public bool TryUseItem(string itemId)
        {
            InventoryItemDefinition definition = FindDefinition(itemId);
            if (definition == null || definition.Kind != InventoryItemKind.Consumable || Count(itemId) <= 0)
                return false;
            if (definition.HealthRestoration <= 0f && definition.EnergyRestoration <= 0f) return false;
            if (!TryRemoveItem(itemId, 1)) return false;
            if (health != null) health.Restore(definition.HealthRestoration);
            if (energy != null) energy.Restore(definition.EnergyRestoration);
            return true;
        }

        public void AddCurrency(int amount)
        {
            if (amount <= 0) return;
            currency = currency > int.MaxValue - amount ? int.MaxValue : currency + amount;
            InventoryChanged?.Invoke();
        }

        public bool TrySpendCurrency(int amount)
        {
            if (amount <= 0 || currency < amount) return false;
            currency -= amount;
            InventoryChanged?.Invoke();
            return true;
        }

        public void Capture(GameSaveData data)
        {
            if (data == null) return;
            var saved = new List<InventoryStackSaveData>(items.Count);
            for (int index = 0; index < items.Count; index++)
            {
                InventoryStack item = items[index];
                if (item == null || item.Quantity <= 0 || FindDefinition(item.ItemId) == null) continue;
                saved.Add(new InventoryStackSaveData { itemId = item.ItemId, quantity = item.Quantity });
            }
            data.inventoryStacks = saved.ToArray();
            data.currency = currency;
            data.inventoryItemIds = Array.Empty<string>();
        }

        public void Restore(GameSaveData data)
        {
            items.Clear();
            currency = Mathf.Max(0, data != null ? data.currency : 0);
            if (data != null && data.inventoryStacks != null && data.inventoryStacks.Length > 0)
            {
                for (int index = 0; index < data.inventoryStacks.Length; index++)
                {
                    InventoryStackSaveData saved = data.inventoryStacks[index];
                    if (saved == null || saved.quantity <= 0 || FindDefinition(saved.itemId) == null) continue;
                    TryAddItem(saved.itemId, saved.quantity);
                }
            }
            else if (data != null && data.inventoryItemIds != null)
            {
                for (int index = 0; index < data.inventoryItemIds.Length; index++)
                    TryAddItem(data.inventoryItemIds[index], 1);
            }
            InventoryChanged?.Invoke();
        }

        private InventoryItemDefinition FindDefinition(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || itemCatalogue == null) return null;
            for (int index = 0; index < itemCatalogue.Length; index++)
                if (itemCatalogue[index] != null && itemCatalogue[index].ItemId == id)
                    return itemCatalogue[index];
            return null;
        }
    }
}