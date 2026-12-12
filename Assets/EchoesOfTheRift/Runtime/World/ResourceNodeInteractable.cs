using UnityEngine;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class ResourceNodeInteractable : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private string itemId;
        [SerializeField] private string displayNameArabic = "مورد";
        [SerializeField] private string displayNameEnglish = "Resource";
        [SerializeField, Min(1)] private int quantity = 1;
        [SerializeField, Min(1f)] private float respawnSeconds = 150f;
        [SerializeField] private string persistentId;
        [SerializeField] private WorldPersistentState worldState;
        [SerializeField] private string additionalQuestSignalId;
        private bool isPersistentDrop;

        private Renderer[] renderers;
        private Collider[] colliders;
        private bool depleted;
        private float respawnAt;

        public void Configure(string resourceItemId, string arabicName,
            string englishName, int amount, float respawnDelay = 150f,
            WorldPersistentState persistence = null, string stableId = null,
            string objectiveSignalId = null)
        {
            itemId = resourceItemId;
            displayNameArabic = arabicName;
            displayNameEnglish = englishName;
            quantity = Mathf.Max(1, amount);
            respawnSeconds = Mathf.Max(1f, respawnDelay);
            worldState = persistence;
            if (!string.IsNullOrWhiteSpace(stableId)) persistentId = stableId.Trim();
            isPersistentDrop = worldState != null && !string.IsNullOrWhiteSpace(persistentId);
            if (!string.IsNullOrWhiteSpace(objectiveSignalId))
                additionalQuestSignalId = objectiveSignalId.Trim();
        }

        private void Awake()
        {
            CacheVisuals();
        }

        private void CacheVisuals()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
        }

        public bool CanInteract(GameObject interactor)
        {
            RefreshPersistentState();
            if (depleted || interactor == null) return false;
            PlayerInventory inventory = interactor.GetComponentInParent<PlayerInventory>();
            return inventory != null && inventory.CanAddItem(itemId, quantity);
        }

        public string GetPrompt(GameObject interactor)
        {
            RefreshPersistentState();
            PlayerInventory inventory = interactor != null
                ? interactor.GetComponentInParent<PlayerInventory>() : null;
            if (inventory != null && !inventory.CanAddItem(itemId, quantity))
                return GameLocale.Text("الحقيبة ممتلئة", "Inventory is full");
            return depleted
                ? GameLocale.Text("المورد ينمو من جديد...", "Resource is regrowing...")
                : GameLocale.Text("اجمع: ", "Gather: ") +
                  GameLocale.Text(displayNameArabic, displayNameEnglish);
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            PlayerInventory inventory = interactor.GetComponentInParent<PlayerInventory>();
            if (inventory == null || !inventory.TryAddItem(itemId, quantity)) return;

            depleted = true;
            respawnAt = Time.time + respawnSeconds;
            SetVisible(false);
            if (isPersistentDrop)
            {
                worldState.MarkWorldDropCollected(persistentId);
                PlayerSaveController save = interactor.GetComponentInParent<PlayerSaveController>();
                if (save != null && !save.SaveNow(out string error))
                    Debug.LogWarning("World drop checkpoint failed: " + error, this);
            }
            QuestSignalBus.Publish("world.resource_gathered", quantity);
            QuestSignalBus.Publish("world.resource_gathered." + itemId, quantity);
            if (!string.IsNullOrWhiteSpace(additionalQuestSignalId))
                QuestSignalBus.Publish(additionalQuestSignalId, quantity);
        }

        private void Update()
        {
            RefreshPersistentState();
            if (!depleted || isPersistentDrop || Time.time < respawnAt) return;
            depleted = false;
            SetVisible(true);
        }

        private void RefreshPersistentState()
        {
            if (!isPersistentDrop || depleted || worldState == null) return;
            if (!worldState.IsWorldDropCollected(persistentId)) return;
            depleted = true;
            SetVisible(false);
        }

        private void SetVisible(bool value)
        {
            if (renderers == null || colliders == null) CacheVisuals();
            for (int index = 0; index < renderers.Length; index++)
                if (renderers[index] != null) renderers[index].enabled = value;
            for (int index = 0; index < colliders.Length; index++)
                if (colliders[index] != null) colliders[index].enabled = value;
        }
    }
}