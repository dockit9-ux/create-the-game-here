using UnityEngine;
using UnityEngine.Events;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class TreasureCache : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private string promptArabic = "افتح الصندوق";
        [SerializeField] private string promptEnglish = "Open treasure cache";
        [SerializeField, Min(0f)] private float energyReward = 15f;
        [SerializeField, Min(0f)] private float healingReward = 10f;
        [SerializeField] private bool startsOpened;
        [SerializeField] private string persistentId;
        [SerializeField, Min(0)] private int currencyReward = 18;
        [SerializeField] private InventoryItemDefinition rewardItem;
        [SerializeField, Min(0)] private int rewardItemCount = 1;
        [SerializeField] private InventoryItemDefinition bonusRewardItem;
        [SerializeField, Min(0)] private int bonusRewardItemCount;
        private PlayerInventory inventory;
        [SerializeField] private UnityEvent onOpened;

        private bool opened;
        public bool IsOpened => opened;

        public void Configure(PlayerInventory playerInventory, InventoryItemDefinition item,
            int itemCount, int currencyAmount, InventoryItemDefinition bonusItem = null,
            int bonusItemCount = 0, string stableId = null)
        {
            inventory = playerInventory;
            rewardItem = item;
            rewardItemCount = Mathf.Max(0, itemCount);
            currencyReward = Mathf.Max(0, currencyAmount);
            bonusRewardItem = bonusItem;
            bonusRewardItemCount = Mathf.Max(0, bonusItemCount);
            if (!string.IsNullOrWhiteSpace(stableId)) persistentId = stableId.Trim();
        }

        private void Awake()
        {
            opened = startsOpened;
        }

        public bool CanInteract(GameObject interactor)
        {
            RefreshPersistentState(interactor);
            if (opened || interactor == null) return false;
            PlayerInventory currentInventory = inventory != null
                ? inventory : interactor.GetComponentInParent<PlayerInventory>();
            return currentInventory != null && CanAcceptRewards(currentInventory);
        }

        public string GetPrompt(GameObject interactor)
        {
            RefreshPersistentState(interactor);
            if (opened) return string.Empty;
            PlayerInventory currentInventory = inventory != null
                ? inventory : interactor != null
                    ? interactor.GetComponentInParent<PlayerInventory>() : null;
            return currentInventory != null && !CanAcceptRewards(currentInventory)
                ? GameLocale.Text("الحقيبة ممتلئة — أفرغ مساحة أولاً",
                    "Inventory full — make room first")
                : GameLocale.Text(promptArabic, promptEnglish);
        }

        private bool CanAcceptRewards(PlayerInventory currentInventory)
        {
            if (rewardItem != null && rewardItemCount > 0 &&
                !currentInventory.CanAddItem(rewardItem.ItemId, rewardItemCount))
                return false;
            if (bonusRewardItem != null && bonusRewardItemCount > 0 &&
                !currentInventory.CanAddItem(bonusRewardItem.ItemId, bonusRewardItemCount))
                return false;
            return true;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            if (inventory == null) inventory = interactor.GetComponentInParent<PlayerInventory>();
            if (inventory == null || !CanAcceptRewards(inventory)) return;

            bool primaryGranted = rewardItem == null || rewardItemCount <= 0 ||
                inventory.TryAddItem(rewardItem.ItemId, rewardItemCount);
            if (!primaryGranted) return;

            bool bonusGranted = bonusRewardItem == null || bonusRewardItemCount <= 0 ||
                inventory.TryAddItem(bonusRewardItem.ItemId, bonusRewardItemCount);
            if (!bonusGranted)
            {
                if (rewardItem != null && rewardItemCount > 0)
                    inventory.TryRemoveItem(rewardItem.ItemId, rewardItemCount);
                return;
            }

            // Commit the cache only after every item has been added successfully.
            opened = true;
            WorldPersistentState worldState = interactor.GetComponentInParent<WorldPersistentState>();
            worldState?.MarkCacheOpened(persistentId);
            CombatHealth health = interactor.GetComponentInParent<CombatHealth>();
            EnergyResource resource = interactor.GetComponentInParent<EnergyResource>();
            if (health != null) health.Restore(healingReward);
            if (resource != null) resource.Restore(energyReward);
            inventory.AddCurrency(currencyReward);
            interactor.GetComponentInParent<PlayerSaveController>()?.SaveNow(out _);
            QuestSignalBus.Publish("world.treasure_opened", 1);
            onOpened?.Invoke();
        }
        private void RefreshPersistentState(GameObject interactor)
        {
            if (opened || string.IsNullOrWhiteSpace(persistentId) || interactor == null) return;
            WorldPersistentState worldState = interactor.GetComponentInParent<WorldPersistentState>();
            if (worldState != null && worldState.IsCacheOpened(persistentId))
                opened = true;
        }

    }
}
