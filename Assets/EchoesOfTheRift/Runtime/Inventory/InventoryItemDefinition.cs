using UnityEngine;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.Inventory
{
    public enum InventoryItemKind { Consumable, Material, KeyItem, QuestItem }

    [CreateAssetMenu(menuName = "Echoes of the Rift/Inventory/Item", fileName = "Item_")]
    public sealed class InventoryItemDefinition : ScriptableObject
    {
        [SerializeField] private string itemId = "item.new";
        [SerializeField] private string displayNameArabic = "عنصر جديد";
        [SerializeField] private string displayNameEnglish = "New Item";
        [SerializeField] private InventoryItemKind kind;
        [SerializeField, Min(1)] private int maximumStack = 20;
        [SerializeField, Min(0f)] private float healthRestoration;
        [SerializeField, Min(0f)] private float energyRestoration;

        public string ItemId => itemId;
        public string DisplayName => GameLocale.Text(displayNameArabic, displayNameEnglish);
        public string DisplayNameArabic => displayNameArabic;
        public string DisplayNameEnglish => displayNameEnglish;
        public InventoryItemKind Kind => kind;
        public int MaximumStack => maximumStack;
        public float HealthRestoration => healthRestoration;
        public float EnergyRestoration => energyRestoration;

        public void Configure(string id, string arabicName, string englishName,
            InventoryItemKind itemKind, int stackLimit, float health, float energy)
        {
            itemId = id;
            displayNameArabic = arabicName;
            displayNameEnglish = englishName;
            kind = itemKind;
            maximumStack = Mathf.Max(1, stackLimit);
            healthRestoration = Mathf.Max(0f, health);
            energyRestoration = Mathf.Max(0f, energy);
        }
    }
}