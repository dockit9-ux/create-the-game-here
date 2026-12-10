using UnityEngine;
using UnityEngine.Events;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Inventory;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class TreasureCache : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private string promptArabic = "افتح الصندوق";
        [SerializeField, Min(0f)] private float energyReward = 15f;
        [SerializeField, Min(0f)] private float healingReward = 10f;
        [SerializeField] private bool startsOpened;
        [SerializeField, Min(0)] private int currencyReward = 18;
        [SerializeField] private InventoryItemDefinition rewardItem;
        [SerializeField, Min(0)] private int rewardItemCount = 1;
        private PlayerInventory inventory;
        [SerializeField] private UnityEvent onOpened;

        private bool opened;
        public bool IsOpened => opened;

        public void Configure(PlayerInventory playerInventory, InventoryItemDefinition item,
            int itemCount, int currencyAmount)
        {
            inventory = playerInventory;
            rewardItem = item;
            rewardItemCount = Mathf.Max(0, itemCount);
            currencyReward = Mathf.Max(0, currencyAmount);
        }

        private void Awake()
        {
            opened = startsOpened;
        }

        public bool CanInteract(GameObject interactor)
        {
            return !opened && interactor != null;
        }

        public string GetPrompt(GameObject interactor)
        {
            return opened ? string.Empty : promptArabic;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            opened = true;

            CombatHealth health = interactor.GetComponentInParent<CombatHealth>();
            EnergyResource resource = interactor.GetComponentInParent<EnergyResource>();
            if (health != null) health.Restore(healingReward);
            if (resource != null) resource.Restore(energyReward);
            if (inventory == null) inventory = interactor.GetComponentInParent<PlayerInventory>();
            if (inventory != null)
            {
                inventory.AddCurrency(currencyReward);
                if (rewardItem != null && rewardItemCount > 0)
                    inventory.TryAddItem(rewardItem.ItemId, rewardItemCount);
            }
            QuestSignalBus.Publish("world.treasure_opened", 1);
            onOpened?.Invoke();
        }
    }
}
