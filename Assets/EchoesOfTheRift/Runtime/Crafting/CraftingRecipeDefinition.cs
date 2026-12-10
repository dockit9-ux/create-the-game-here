using System;
using UnityEngine;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.Crafting
{
    [Serializable]
    public struct CraftingIngredient
    {
        [SerializeField] private string itemId;
        [SerializeField, Min(1)] private int quantity;
        public string ItemId => itemId;
        public int Quantity => Mathf.Max(1, quantity);

        public CraftingIngredient(string id, int amount)
        {
            itemId = id;
            quantity = Mathf.Max(1, amount);
        }
    }

    [CreateAssetMenu(menuName = "Echoes of the Rift/Crafting/Recipe", fileName = "Recipe_")]
    public sealed class CraftingRecipeDefinition : ScriptableObject
    {
        [SerializeField] private string recipeId = "recipe.new";
        [SerializeField] private string displayNameArabic = "وصفة جديدة";
        [SerializeField] private string displayNameEnglish = "New Recipe";
        [SerializeField] private CraftingIngredient[] ingredients = Array.Empty<CraftingIngredient>();
        [SerializeField] private string outputItemId;
        [SerializeField, Min(1)] private int outputQuantity = 1;
        [SerializeField, Min(0)] private int currencyCost;

        public string RecipeId => recipeId;
        public string DisplayName => GameLocale.Text(displayNameArabic, displayNameEnglish);
        public CraftingIngredient[] Ingredients => ingredients ?? Array.Empty<CraftingIngredient>();
        public string OutputItemId => outputItemId;
        public int OutputQuantity => Mathf.Max(1, outputQuantity);
        public int CurrencyCost => Mathf.Max(0, currencyCost);

        public void Configure(string id, string arabicName, string englishName,
            CraftingIngredient[] requiredIngredients, string outputId,
            int outputAmount, int cost)
        {
            recipeId = id;
            displayNameArabic = arabicName;
            displayNameEnglish = englishName;
            ingredients = requiredIngredients ?? Array.Empty<CraftingIngredient>();
            outputItemId = outputId;
            outputQuantity = Mathf.Max(1, outputAmount);
            currencyCost = Mathf.Max(0, cost);
        }
    }
}