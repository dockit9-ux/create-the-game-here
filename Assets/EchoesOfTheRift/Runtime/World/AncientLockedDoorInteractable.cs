using System.Collections;
using UnityEngine;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class AncientLockedDoorInteractable : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private string keyItemId = "item.ancient_key";
        [SerializeField, Min(30f)] private float swingAngle = 94f;
        [SerializeField, Min(0.1f)] private float openDuration = 1.1f;
        [SerializeField] private string persistentId;
        [SerializeField] private WorldPersistentState worldState;
        private bool restoreChecked;
        private Collider[] doorColliders;
        private bool isOpen;
        private bool isOpening;

        public void ConfigurePersistentState(WorldPersistentState persistence, string stableId)
        {
            worldState = persistence;
            if (!string.IsNullOrWhiteSpace(stableId)) persistentId = stableId.Trim();
        }

        private void Awake()
        {
            doorColliders = GetComponentsInChildren<Collider>(true);
        }

        private void Update()
        {
            if (restoreChecked || worldState == null) return;
            restoreChecked = true;
            if (worldState.IsDoorOpened(persistentId)) ApplyOpenState();
        }

        public bool CanInteract(GameObject interactor)
        {
            return !isOpen && !isOpening && interactor != null;
        }

        public string GetPrompt(GameObject interactor)
        {
            if (isOpen) return string.Empty;
            PlayerInventory inventory = interactor != null
                ? interactor.GetComponentInParent<PlayerInventory>() : null;
            return inventory != null && inventory.Count(keyItemId) > 0
                ? GameLocale.Text("استخدم مفتاح الأطلال لفتح الباب", "Use the Ancient Key to open the door")
                : GameLocale.Text("باب مختوم — يحتاج مفتاح الأطلال", "Sealed door — requires the Ancient Ruins Key");
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            PlayerInventory inventory = interactor.GetComponentInParent<PlayerInventory>();
            if (inventory == null || inventory.Count(keyItemId) <= 0) return;
            StartCoroutine(OpenDoor(interactor));
        }

        private IEnumerator OpenDoor(GameObject interactor)
        {
            isOpening = true;
            Quaternion start = transform.localRotation;
            Quaternion finish = start * Quaternion.Euler(0f, swingAngle, 0f);
            float elapsed = 0f;
            while (elapsed < openDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / openDuration));
                transform.localRotation = Quaternion.Slerp(start, finish, progress);
                yield return null;
            }

            transform.localRotation = finish;
            for (int index = 0; index < doorColliders.Length; index++)
                if (doorColliders[index] != null && !doorColliders[index].isTrigger)
                    doorColliders[index].enabled = false;

            isOpen = true;
            isOpening = false;
            worldState?.MarkDoorOpened(persistentId);
            QuestSignalBus.Publish("world.ancient_door_opened", 1);
            PlayerSaveController save = interactor.GetComponentInParent<PlayerSaveController>();
            if (save != null && !save.SaveNow(out string error))
                Debug.LogWarning("Ancient door checkpoint failed: " + error, this);
        }
        private void ApplyOpenState()
        {
            if (isOpen) return;
            isOpen = true;
            isOpening = false;
            transform.localRotation *= Quaternion.Euler(0f, swingAngle, 0f);
            if (doorColliders == null) doorColliders = GetComponentsInChildren<Collider>(true);
            for (int index = 0; index < doorColliders.Length; index++)
                if (doorColliders[index] != null && !doorColliders[index].isTrigger)
                    doorColliders[index].enabled = false;
        }

    }
}