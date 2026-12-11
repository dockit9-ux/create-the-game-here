using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Player;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.World;
using EchoesOfTheRift.UI;

namespace EchoesOfTheRift.Crafting
{
    [DisallowMultipleComponent]
    public sealed class PlayerCraftingController : MonoBehaviour
    {
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private CraftingRecipeDefinition[] recipes;
        [SerializeField] private PlayerSaveController saveController;
        [SerializeField] private MobileTouchInput mobileInput;
        [SerializeField] private ThirdPersonPlayerMotor motor;
        [SerializeField] private PlayerCombatController combat;
        [SerializeField] private PlayerAbilityCaster abilityCaster;
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private LockOnTargeting targetLock;
        [SerializeField] private WorldMapController worldMap;

        private bool isOpen;
        private float previousTimeScale = 1f;
        private bool motorWasEnabled;
        private bool combatWasEnabled;
        private bool abilityWasEnabled;
        private bool interactorWasEnabled;
        private bool targetLockWasEnabled;
        private bool mapWasEnabled;
        private Vector2 scrollPosition;
        private string statusMessage;
        private GUIStyle headingStyle;
        private GUIStyle detailStyle;

        public bool IsOpen => isOpen;
        public CraftingRecipeDefinition[] Recipes => recipes ?? System.Array.Empty<CraftingRecipeDefinition>();
        public string StatusMessage => statusMessage ?? string.Empty;

        public void Configure(PlayerInventory playerInventory, CraftingRecipeDefinition[] recipeCatalogue,
            PlayerSaveController save, MobileTouchInput touch, ThirdPersonPlayerMotor playerMotor,
            PlayerCombatController playerCombat, PlayerAbilityCaster playerAbilities,
            PlayerInteractor playerInteractor, LockOnTargeting playerTargetLock,
            WorldMapController map)
        {
            inventory = playerInventory;
            recipes = recipeCatalogue;
            saveController = save;
            mobileInput = touch;
            motor = playerMotor;
            combat = playerCombat;
            abilityCaster = playerAbilities;
            interactor = playerInteractor;
            targetLock = playerTargetLock;
            worldMap = map;
        }

        private void Awake()
        {
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
            if (saveController == null) saveController = GetComponent<PlayerSaveController>();
            if (mobileInput == null) mobileInput = GetComponent<MobileTouchInput>();
            if (motor == null) motor = GetComponent<ThirdPersonPlayerMotor>();
            if (combat == null) combat = GetComponent<PlayerCombatController>();
            if (abilityCaster == null) abilityCaster = GetComponent<PlayerAbilityCaster>();
            if (interactor == null) interactor = GetComponent<PlayerInteractor>();
            if (targetLock == null) targetLock = GetComponent<LockOnTargeting>();
            if (worldMap == null) worldMap = GetComponent<WorldMapController>();
        }

        private void Update()
        {
            if (isOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                CloseStation();
        }

        public bool OpenStation()
        {
            if (isOpen || inventory == null || recipes == null || recipes.Length == 0)
                return false;

            isOpen = true;
            statusMessage = GameLocale.Text("اجمع المواد واصنع ما تحتاجه.", "Gather materials and craft what you need.");
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            CaptureAndDisableControls();
            mobileInput?.SetInputBlocked(true);
            return true;
        }

        public void CloseStation()
        {
            if (!isOpen) return;
            isOpen = false;
            Time.timeScale = previousTimeScale;
            mobileInput?.SetInputBlocked(false);
            RestoreControls();
        }

        private void CaptureAndDisableControls()
        {
            motorWasEnabled = motor != null && motor.enabled;
            combatWasEnabled = combat != null && combat.enabled;
            abilityWasEnabled = abilityCaster != null && abilityCaster.enabled;
            interactorWasEnabled = interactor != null && interactor.enabled;
            targetLockWasEnabled = targetLock != null && targetLock.enabled;
            mapWasEnabled = worldMap != null && worldMap.enabled;

            if (motor != null) motor.enabled = false;
            if (combat != null) combat.enabled = false;
            if (abilityCaster != null) abilityCaster.enabled = false;
            if (interactor != null) interactor.enabled = false;
            if (targetLock != null) targetLock.enabled = false;
            if (worldMap != null) worldMap.enabled = false;
        }

        private void RestoreControls()
        {
            if (motor != null) motor.enabled = motorWasEnabled;
            if (combat != null) combat.enabled = combatWasEnabled;
            if (abilityCaster != null) abilityCaster.enabled = abilityWasEnabled;
            if (interactor != null) interactor.enabled = interactorWasEnabled;
            if (targetLock != null) targetLock.enabled = targetLockWasEnabled;
            if (worldMap != null) worldMap.enabled = mapWasEnabled;
        }

        public bool CanCraft(CraftingRecipeDefinition recipe, out string reason)
        {
            reason = null;
            if (recipe == null || inventory == null)
            {
                reason = GameLocale.Text("الوصفة أو الحقيبة غير متاحة.", "Recipe or inventory unavailable.");
                return false;
            }

            CraftingIngredient[] ingredients = recipe.Ingredients;
            for (int index = 0; index < ingredients.Length; index++)
            {
                CraftingIngredient ingredient = ingredients[index];
                int owned = inventory.Count(ingredient.ItemId);
                if (owned < ingredient.Quantity)
                {
                    InventoryItemDefinition item = inventory.GetItemDefinition(ingredient.ItemId);
                    string name = item != null ? item.DisplayName : ingredient.ItemId;
                    reason = GameLocale.Text("ينقصك ", "Missing ") + name + " (" +
                        owned + "/" + ingredient.Quantity + ").";
                    return false;
                }
            }

            if (inventory.Currency < recipe.CurrencyCost)
            {
                reason = GameLocale.Text("العملات غير كافية.", "Not enough currency.");
                return false;
            }
            if (!inventory.CanAddItem(recipe.OutputItemId, recipe.OutputQuantity))
            {
                reason = GameLocale.Text("الحقيبة ممتلئة.", "Inventory is full.");
                return false;
            }
            return true;
        }

        public bool TryCraft(CraftingRecipeDefinition recipe)
        {
            if (!CanCraft(recipe, out string reason))
            {
                statusMessage = reason;
                return false;
            }

            var consumed = new List<CraftingIngredient>();
            CraftingIngredient[] ingredients = recipe.Ingredients;
            for (int index = 0; index < ingredients.Length; index++)
            {
                CraftingIngredient ingredient = ingredients[index];
                if (!inventory.TryRemoveItem(ingredient.ItemId, ingredient.Quantity))
                {
                    RestoreIngredients(consumed);
                    statusMessage = GameLocale.Text("تعذر استهلاك المواد؛ لم تُكمل الصنعة.", "Could not consume ingredients; crafting was cancelled.");
                    return false;
                }
                consumed.Add(ingredient);
            }

            if (recipe.CurrencyCost > 0 && !inventory.TrySpendCurrency(recipe.CurrencyCost))
            {
                RestoreIngredients(consumed);
                statusMessage = GameLocale.Text("تعذر خصم العملات؛ أُعيدت المواد.", "Could not spend currency; ingredients were returned.");
                return false;
            }

            if (!inventory.TryAddItem(recipe.OutputItemId, recipe.OutputQuantity))
            {
                if (recipe.CurrencyCost > 0) inventory.AddCurrency(recipe.CurrencyCost);
                RestoreIngredients(consumed);
                statusMessage = GameLocale.Text("تعذر إضافة الناتج؛ أُعيدت المواد.", "Could not add the result; ingredients were returned.");
                return false;
            }

            if (saveController != null && !saveController.SaveNow(out string error))
                statusMessage = GameLocale.Text("تمت الصنعة، لكن فشل الحفظ: ", "Crafted, but save failed: ") + error;
            else
                statusMessage = GameLocale.Text("تم صنع ", "Crafted ") + recipe.DisplayName + ".";
            return true;
        }

        private void RestoreIngredients(List<CraftingIngredient> consumed)
        {
            for (int index = 0; index < consumed.Count; index++)
                inventory.TryAddItem(consumed[index].ItemId, consumed[index].Quantity);
        }

        private void OnDisable()
        {
            if (isOpen) CloseStation();
        }

        private void OnGUI()
        {
            if (PremiumCraftingShopCanvasView.IsActive || !isOpen) return;
            EnsureStyles();
            GameLocale.ApplyTextAlignment(headingStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            GameLocale.ApplyTextAlignment(detailStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            Rect screenSafe = Screen.safeArea;
            Rect safe = new Rect(screenSafe.x, Screen.height - screenSafe.yMax,
                screenSafe.width, screenSafe.height);
            GUI.color = new Color(0f, 0f, 0f, 0.76f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float width = Mathf.Min(560f, safe.width - 24f);
            float height = Mathf.Min(600f, safe.height - 24f);
            Rect panel = new Rect(safe.center.x - width * 0.5f, safe.center.y - height * 0.5f,
                width, height);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? panel.x + 102f : panel.x + 18f, panel.y + 12f, width - 120f, 34f),
                GameLocale.ForDisplay(GameLocale.Text("طاولة الصنع", "Crafting Table")), headingStyle);
            if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? panel.x + 18f : panel.xMax - 94f, panel.y + 12f, 76f, 32f),
                GameLocale.ForDisplay(GameLocale.Text("إغلاق", "Close"))))
            {
                CloseStation();
                return;
            }

            GUI.Label(new Rect(panel.x + 18f, panel.y + 50f, width - 36f, 30f),
                GameLocale.ForDisplay(GameLocale.Text("العملات: ", "Currency: ") + inventory.Currency), detailStyle);

            Rect view = new Rect(panel.x + 10f, panel.y + 82f, width - 20f, height - 138f);
            Rect content = new Rect(0f, 0f, view.width - 24f, Mathf.Max(320f, recipes.Length * 112f));
            scrollPosition = GUI.BeginScrollView(view, scrollPosition, content);
            float y = 6f;
            for (int index = 0; index < recipes.Length; index++)
            {
                CraftingRecipeDefinition recipe = recipes[index];
                if (recipe == null) continue;
                GUI.Box(new Rect(4f, y, content.width - 8f, 102f), GUIContent.none);
                GUI.Label(new Rect(GameLocale.IsRightToLeft ? 150f : 16f, y + 8f, content.width - 168f, 26f),
                    GameLocale.ForDisplay(recipe.DisplayName + "  →  " + OutputName(recipe)), headingStyle);
                GUI.Label(new Rect(GameLocale.IsRightToLeft ? 150f : 16f, y + 38f, content.width - 168f, 24f),
                    GameLocale.ForDisplay(IngredientSummary(recipe)), detailStyle);
                GUI.Label(new Rect(GameLocale.IsRightToLeft ? 150f : 16f, y + 64f, content.width - 190f, 24f),
                    GameLocale.ForDisplay(GameLocale.Text("تكلفة: ", "Cost: ") + recipe.CurrencyCost), detailStyle);

                bool canCraft = CanCraft(recipe, out string reason);
                GUI.enabled = canCraft;
                if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? 8f : content.width - 158f, y + 62f, 140f, 30f),
                    GameLocale.ForDisplay(GameLocale.Text("اصنع", "Craft"))))
                    TryCraft(recipe);
                GUI.enabled = true;
                if (!canCraft)
                    GUI.Label(new Rect(GameLocale.IsRightToLeft ? 150f : 16f, y + 82f, content.width - 168f, 18f), GameLocale.ForDisplay(reason), detailStyle);
                y += 110f;
            }
            GUI.EndScrollView();

            if (!string.IsNullOrEmpty(statusMessage))
                GUI.Label(new Rect(panel.x + 16f, panel.yMax - 48f, width - 32f, 34f),
                    GameLocale.ForDisplay(statusMessage), detailStyle);
        }

        private string IngredientSummary(CraftingRecipeDefinition recipe)
        {
            var builder = new System.Text.StringBuilder();
            CraftingIngredient[] ingredients = recipe.Ingredients;
            for (int index = 0; index < ingredients.Length; index++)
            {
                CraftingIngredient ingredient = ingredients[index];
                InventoryItemDefinition item = inventory.GetItemDefinition(ingredient.ItemId);
                if (index > 0) builder.Append("  •  ");
                builder.Append(item != null ? item.DisplayName : ingredient.ItemId);
                builder.Append(" x");
                builder.Append(ingredient.Quantity);
            }
            return builder.ToString();
        }

        private string OutputName(CraftingRecipeDefinition recipe)
        {
            InventoryItemDefinition item = inventory.GetItemDefinition(recipe.OutputItemId);
            return item != null ? item.DisplayName : recipe.OutputItemId;
        }

        private void EnsureStyles()
        {
            if (headingStyle != null) return;
            headingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 43, 13, 20),
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.88f, 0.92f, 1f) },
                wordWrap = true
            };
            detailStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 58, 10, 15),
                normal = { textColor = Color.white },
                wordWrap = true
            };
        }
    }
}