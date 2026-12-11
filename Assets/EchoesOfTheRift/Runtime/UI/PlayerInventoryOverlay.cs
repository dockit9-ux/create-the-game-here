using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Crafting;
using EchoesOfTheRift.Diagnostics;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Player;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.Shops;
using EchoesOfTheRift.Settings;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.UI
{
    [DisallowMultipleComponent]
    public sealed class PlayerInventoryOverlay : MonoBehaviour
    {
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private PlayerSaveController saveController;
        [SerializeField] private MobileTouchInput mobileInput;
        [SerializeField] private GameSettingsController settings;
        [SerializeField] private WorldMapController worldMap;
        [SerializeField] private PlayerCraftingController crafting;
        [SerializeField] private PerformanceDiagnosticsOverlay diagnostics;
        [SerializeField] private PlayerEquipmentShopController shopController;
        [SerializeField] private ThirdPersonPlayerMotor motor;
        [SerializeField] private PlayerCombatController combat;
        [SerializeField] private PlayerAbilityCaster abilityCaster;
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private LockOnTargeting targetLock;

        private bool isOpen;
        private float previousTimeScale = 1f;
        private bool motorWasEnabled;
        private bool combatWasEnabled;
        private bool abilityWasEnabled;
        private bool interactorWasEnabled;
        private bool targetLockWasEnabled;
        private bool settingsWasEnabled;
        private bool mapWasEnabled;
        private bool diagnosticsWasEnabled;
        private Vector2 scrollPosition;
        private string statusMessage;
        private GUIStyle headingStyle;
        private GUIStyle detailStyle;

        public bool IsOpen => isOpen;
        public PlayerInventory InventoryData => inventory;
        public string StatusMessage => statusMessage ?? string.Empty;

        public void UseItemFromUI(string itemId)
        {
            UseItem(itemId);
        }

        public void Configure(PlayerInventory playerInventory, PlayerSaveController save,
            MobileTouchInput touch, GameSettingsController gameSettings, WorldMapController map,
            PlayerCraftingController craftingController, PerformanceDiagnosticsOverlay performance,
            PlayerEquipmentShopController shop,
            ThirdPersonPlayerMotor playerMotor, PlayerCombatController playerCombat,
            PlayerAbilityCaster playerAbilities, PlayerInteractor playerInteractor,
            LockOnTargeting playerTargetLock)
        {
            inventory = playerInventory;
            saveController = save;
            mobileInput = touch;
            settings = gameSettings;
            worldMap = map;
            crafting = craftingController;
            diagnostics = performance;
            shopController = shop;
            motor = playerMotor;
            combat = playerCombat;
            abilityCaster = playerAbilities;
            interactor = playerInteractor;
            targetLock = playerTargetLock;
        }

        public bool OpenInventory()
        {
            if (isOpen || inventory == null ||
                (settings != null && (settings.IsPaused || settings.IsSettingsOpen)) ||
                (worldMap != null && worldMap.IsOpen) ||
                (crafting != null && crafting.IsOpen) ||
                (shopController != null && shopController.IsOpen) ||
                (diagnostics != null && diagnostics.IsVisible))
                return false;

            isOpen = true;
            statusMessage = string.Empty;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;

            motorWasEnabled = motor != null && motor.enabled;
            combatWasEnabled = combat != null && combat.enabled;
            abilityWasEnabled = abilityCaster != null && abilityCaster.enabled;
            interactorWasEnabled = interactor != null && interactor.enabled;
            targetLockWasEnabled = targetLock != null && targetLock.enabled;
            settingsWasEnabled = settings != null && settings.enabled;
            mapWasEnabled = worldMap != null && worldMap.enabled;
            diagnosticsWasEnabled = diagnostics != null && diagnostics.enabled;

            if (motor != null) motor.enabled = false;
            if (combat != null) combat.enabled = false;
            if (abilityCaster != null) abilityCaster.enabled = false;
            if (interactor != null) interactor.enabled = false;
            if (targetLock != null) targetLock.enabled = false;
            if (settings != null) settings.enabled = false;
            if (worldMap != null) worldMap.enabled = false;
            if (diagnostics != null) diagnostics.enabled = false;
            mobileInput?.SetInputBlocked(true);
            return true;
        }

        public void CloseInventory()
        {
            if (!isOpen) return;
            isOpen = false;
            Time.timeScale = previousTimeScale;
            if (motor != null) motor.enabled = motorWasEnabled;
            if (combat != null) combat.enabled = combatWasEnabled;
            if (abilityCaster != null) abilityCaster.enabled = abilityWasEnabled;
            if (interactor != null) interactor.enabled = interactorWasEnabled;
            if (targetLock != null) targetLock.enabled = targetLockWasEnabled;
            if (settings != null) settings.enabled = settingsWasEnabled;
            if (worldMap != null) worldMap.enabled = mapWasEnabled;
            if (diagnostics != null) diagnostics.enabled = diagnosticsWasEnabled;
            mobileInput?.SetInputBlocked(false);
        }

        private void Update()
        {
            if (isOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                CloseInventory();
        }

        private void OnDisable()
        {
            if (isOpen) CloseInventory();
        }

        private void OnGUI()
        {
            if (PremiumInventoryJournalCanvasView.IsActive) return;
            if (inventory == null) return;
            Rect screenSafe = Screen.safeArea;
            Rect safe = new Rect(screenSafe.x, Screen.height - screenSafe.yMax,
                screenSafe.width, screenSafe.height);

            if (!isOpen && (settings == null || (!settings.IsPaused && !settings.IsSettingsOpen)) &&
                (worldMap == null || !worldMap.IsOpen) &&
                (crafting == null || !crafting.IsOpen) &&
                (shopController == null || !shopController.IsOpen) &&
                (diagnostics == null || !diagnostics.IsVisible))
            {
                if (GUI.Button(new Rect(safe.x + 12f, safe.y + 172f, 116f, 38f),
                    GameLocale.ForDisplay(GameLocale.Text("الحقيبة", "Inventory"))))
                    OpenInventory();
            }

            if (!isOpen) return;
            EnsureStyles();
            GameLocale.ApplyTextAlignment(headingStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            GameLocale.ApplyTextAlignment(detailStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);

            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float width = Mathf.Min(520f, safe.width - 24f);
            float height = Mathf.Min(620f, safe.height - 24f);
            Rect panel = new Rect(safe.center.x - width * 0.5f,
                safe.center.y - height * 0.5f, width, height);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? panel.x + 112f : panel.x + 18f, panel.y + 12f, width - 130f, 34f),
                GameLocale.ForDisplay(GameLocale.Text("حقيبة المسافر", "Traveler's Inventory")), headingStyle);
            if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? panel.x + 18f : panel.xMax - 94f, panel.y + 12f, 76f, 32f),
                GameLocale.ForDisplay(GameLocale.Text("إغلاق", "Close"))))
            {
                CloseInventory();
                return;
            }

            GUI.Label(new Rect(panel.x + 18f, panel.y + 50f, width - 36f, 30f),
                GameLocale.ForDisplay(GameLocale.Text("العملات: ", "Currency: ") + inventory.Currency +
                "    •    " + GameLocale.Text("الخانات: ", "Slots: ") +
                inventory.Items.Count + "/" + inventory.MaximumSlots), detailStyle);

            Rect view = new Rect(panel.x + 10f, panel.y + 84f, width - 20f, height - 142f);
            const float rowHeight = 58f;
            Rect content = new Rect(0f, 0f, view.width - 22f,
                Mathf.Max(view.height, inventory.Items.Count * rowHeight + 12f));
            scrollPosition = GUI.BeginScrollView(view, scrollPosition, content);

            float y = 6f;
            for (int index = 0; index < inventory.Items.Count; index++)
            {
                InventoryStack stack = inventory.Items[index];
                if (stack == null || stack.Quantity <= 0) continue;
                InventoryItemDefinition definition = inventory.GetItemDefinition(stack.ItemId);
                string name = definition != null ? definition.DisplayName : stack.ItemId;
                GUI.Box(new Rect(4f, y, content.width - 8f, 50f), GUIContent.none);
                GUI.Label(new Rect(GameLocale.IsRightToLeft ? 150f : 16f, y + 7f, content.width - 168f, 26f), GameLocale.ForDisplay(name), detailStyle);
                GUI.Label(new Rect(GameLocale.IsRightToLeft ? 150f : 16f, y + 27f, content.width - 168f, 19f),
                    GameLocale.ForDisplay(GameLocale.Text("الكمية: ", "Quantity: ") + stack.Quantity), detailStyle);

                bool isConsumable = definition != null &&
                    definition.Kind == InventoryItemKind.Consumable;
                GUI.enabled = isConsumable;
                if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? 18f : content.width - 142f, y + 9f, 124f, 32f),
                    GameLocale.ForDisplay(GameLocale.Text("استخدم", "Use"))))
                    UseItem(stack.ItemId);
                GUI.enabled = true;
                y += rowHeight;
            }

            if (inventory.Items.Count == 0)
                GUI.Label(new Rect(16f, y + 12f, content.width - 32f, 36f),
                    GameLocale.ForDisplay(GameLocale.Text("الحقيبة فارغة. اجمع الموارد من العالم.", "Your bag is empty. Gather resources in the world.")),
                    detailStyle);
            GUI.EndScrollView();

            if (!string.IsNullOrEmpty(statusMessage))
                GUI.Label(new Rect(panel.x + 16f, panel.yMax - 48f, width - 32f, 34f),
                    GameLocale.ForDisplay(statusMessage), detailStyle);
        }

        private void UseItem(string itemId)
        {
            InventoryItemDefinition definition = inventory.GetItemDefinition(itemId);
            if (definition == null || definition.Kind != InventoryItemKind.Consumable) return;
            if (!inventory.TryUseItem(itemId))
            {
                statusMessage = GameLocale.Text("لا يمكن استخدام هذا العنصر الآن.", "This item cannot be used right now.");
                return;
            }

            if (saveController != null && !saveController.SaveNow(out string error))
                statusMessage = GameLocale.Text("تم استخدام العنصر، لكن فشل الحفظ: ", "Item used, but save failed: ") + error;
            else
                statusMessage = GameLocale.Text("تم استخدام ", "Used ") + definition.DisplayName + ".";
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