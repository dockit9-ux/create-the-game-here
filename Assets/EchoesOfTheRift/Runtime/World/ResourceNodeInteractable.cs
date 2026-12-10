using UnityEngine;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Quests;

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

        private Renderer[] renderers;
        private Collider[] colliders;
        private bool depleted;
        private float respawnAt;

        public void Configure(string resourceItemId, string arabicName,
            string englishName, int amount, float respawnDelay = 150f)
        {
            itemId = resourceItemId;
            displayNameArabic = arabicName;
            displayNameEnglish = englishName;
            quantity = Mathf.Max(1, amount);
            respawnSeconds = Mathf.Max(1f, respawnDelay);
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
            if (depleted || interactor == null) return false;
            PlayerInventory inventory = interactor.GetComponentInParent<PlayerInventory>();
            return inventory != null && inventory.CanAddItem(itemId, quantity);
        }

        public string GetPrompt(GameObject interactor)
        {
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
            QuestSignalBus.Publish("world.resource_gathered", quantity);
            QuestSignalBus.Publish("world.resource_gathered." + itemId, quantity);
        }

        private void Update()
        {
            if (!depleted || Time.time < respawnAt) return;
            depleted = false;
            SetVisible(true);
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