using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CombatHealth))]
    public sealed class DestructibleWorldObject : MonoBehaviour
    {
        [SerializeField] private string lootItemId;
        [SerializeField] private string lootNameArabic = "مورد";
        [SerializeField] private string lootNameEnglish = "Resource";
        [SerializeField, Min(1)] private int lootQuantity = 1;
        [SerializeField] private string persistentId;
        [SerializeField] private WorldPersistentState worldState;
        private bool restoreChecked;
        private bool dropSpawned;

        private CombatHealth durability;
        private Renderer[] renderers;
        private Collider[] colliders;
        private bool broken;

        public void Configure(string itemId, string arabicName, string englishName, int quantity, WorldPersistentState persistence = null, string stableId = null)
        {
            lootItemId = itemId;
            lootNameArabic = arabicName;
            lootNameEnglish = englishName;
            lootQuantity = Mathf.Max(1, quantity);
            worldState = persistence;
            if (!string.IsNullOrWhiteSpace(stableId)) persistentId = stableId.Trim();
        }

        private void Awake()
        {
            durability = GetComponent<CombatHealth>();
            renderers = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
            if (durability != null) durability.Died += HandleDestroyed;
        }

        private void Update()
        {
            if (restoreChecked) return;
            if (worldState == null && !string.IsNullOrWhiteSpace(persistentId))
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) worldState = player.GetComponent<WorldPersistentState>();
            }
            if (worldState == null) return;
            restoreChecked = true;
            if (worldState.IsObjectDestroyed(persistentId))
            {
                ApplyDestroyedState();
                EnsurePendingDrop();
            }
        }

        private void OnDestroy()
        {
            if (durability != null) durability.Died -= HandleDestroyed;
        }

        private void HandleDestroyed()
        {
            if (broken) return;
            broken = true;
            ApplyDestroyedState();
            if (worldState == null && durability != null && durability.LastDamageInstigator != null)
                worldState = durability.LastDamageInstigator.GetComponentInParent<WorldPersistentState>();
            worldState?.MarkObjectDestroyed(persistentId);
            EnsurePendingDrop();
            QuestSignalBus.Publish("world.object_destroyed", 1);
            PlayerSaveController save = worldState != null ? worldState.GetComponent<PlayerSaveController>() : null;
            if (save != null && !save.SaveNow(out string error))
                Debug.LogWarning("Destroyed object checkpoint failed: " + error, this);
        }

        private void EnsurePendingDrop()
        {
            if (dropSpawned || string.IsNullOrWhiteSpace(lootItemId)) return;
            string dropId = string.IsNullOrWhiteSpace(persistentId) ? null : persistentId + ".drop";
            if (worldState != null && worldState.IsWorldDropCollected(dropId))
            {
                dropSpawned = true;
                return;
            }

            GameObject pickup = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pickup.name = "Dropped Resource - " + lootNameEnglish;
            pickup.transform.position = transform.position + Vector3.up * 0.45f;
            pickup.transform.localScale = Vector3.one * 0.48f;
            pickup.AddComponent<ResourceNodeInteractable>().Configure(
                lootItemId, lootNameArabic, lootNameEnglish, lootQuantity,
                150f, worldState, dropId);
            dropSpawned = true;
        }


        private void ApplyDestroyedState()
        {
            broken = true;
            if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
            if (colliders == null) colliders = GetComponentsInChildren<Collider>(true);
            for (int index = 0; index < renderers.Length; index++)
                if (renderers[index] != null) renderers[index].enabled = false;
            for (int index = 0; index < colliders.Length; index++)
                if (colliders[index] != null) colliders[index].enabled = false;
        }
    }
}