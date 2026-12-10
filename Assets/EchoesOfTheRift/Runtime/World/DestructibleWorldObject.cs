using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Quests;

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

        private CombatHealth durability;
        private Renderer[] renderers;
        private Collider[] colliders;
        private bool broken;

        public void Configure(string itemId, string arabicName, string englishName, int quantity)
        {
            lootItemId = itemId;
            lootNameArabic = arabicName;
            lootNameEnglish = englishName;
            lootQuantity = Mathf.Max(1, quantity);
        }

        private void Awake()
        {
            durability = GetComponent<CombatHealth>();
            renderers = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
            if (durability != null) durability.Died += HandleDestroyed;
        }

        private void OnDestroy()
        {
            if (durability != null) durability.Died -= HandleDestroyed;
        }

        private void HandleDestroyed()
        {
            if (broken) return;
            broken = true;
            for (int index = 0; index < renderers.Length; index++)
                if (renderers[index] != null) renderers[index].enabled = false;
            for (int index = 0; index < colliders.Length; index++)
                if (colliders[index] != null) colliders[index].enabled = false;

            if (!string.IsNullOrWhiteSpace(lootItemId))
            {
                GameObject pickup = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pickup.name = "Dropped Resource - " + lootNameEnglish;
                pickup.transform.position = transform.position + Vector3.up * 0.45f;
                pickup.transform.localScale = Vector3.one * 0.48f;
                pickup.AddComponent<ResourceNodeInteractable>().Configure(
                    lootItemId, lootNameArabic, lootNameEnglish, lootQuantity);
            }
            QuestSignalBus.Publish("world.object_destroyed", 1);
        }
    }
}