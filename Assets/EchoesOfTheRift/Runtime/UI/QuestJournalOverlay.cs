using UnityEngine;
using UnityEngine.InputSystem;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Crafting;
using EchoesOfTheRift.Diagnostics;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.NPCs;
using EchoesOfTheRift.Player;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Settings;
using EchoesOfTheRift.Shops;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.UI
{
    [DisallowMultipleComponent]
    public sealed class QuestJournalOverlay : MonoBehaviour
    {
        [SerializeField] private QuestLog questLog;
        [SerializeField] private MobileTouchInput mobileInput;
        [SerializeField] private GameSettingsController settings;
        [SerializeField] private WorldMapController worldMap;
        [SerializeField] private PerformanceDiagnosticsOverlay diagnostics;
        [SerializeField] private PlayerCraftingController crafting;
        [SerializeField] private PlayerInventoryOverlay inventory;
        [SerializeField] private PlayerEquipmentShopController shop;
        [SerializeField] private ThirdPersonPlayerMotor motor;
        [SerializeField] private PlayerCombatController combat;
        [SerializeField] private PlayerAbilityCaster abilities;
        [SerializeField] private PlayerInteractor interactor;

        private bool isOpen;
        private float previousTimeScale = 1f;
        private bool motorWasEnabled, combatWasEnabled, abilitiesWasEnabled, interactorWasEnabled;
        private bool settingsWasEnabled, mapWasEnabled, diagnosticsWasEnabled;
        private bool craftingWasEnabled, inventoryWasEnabled, shopWasEnabled;
        private Vector2 scrollPosition;
        private GUIStyle titleStyle;
        private GUIStyle lineStyle;

        public bool IsOpen => isOpen;
        public QuestLog JournalData => questLog;

        public void Configure(QuestLog log, MobileTouchInput touch, GameSettingsController gameSettings,
            WorldMapController map, PerformanceDiagnosticsOverlay performance,
            PlayerCraftingController craftingController, PlayerInventoryOverlay inventoryPanel,
            PlayerEquipmentShopController shopController, ThirdPersonPlayerMotor playerMotor,
            PlayerCombatController playerCombat, PlayerAbilityCaster playerAbilities,
            PlayerInteractor playerInteractor)
        {
            questLog = log;
            mobileInput = touch;
            settings = gameSettings;
            worldMap = map;
            diagnostics = performance;
            crafting = craftingController;
            inventory = inventoryPanel;
            shop = shopController;
            motor = playerMotor;
            combat = playerCombat;
            abilities = playerAbilities;
            interactor = playerInteractor;
        }

        public bool OpenJournal()
        {
            if (isOpen || questLog == null ||
                (settings != null && (settings.IsPaused || settings.IsSettingsOpen)) ||
                (worldMap != null && worldMap.IsOpen) ||
                (diagnostics != null && diagnostics.IsVisible) ||
                (crafting != null && crafting.IsOpen) ||
                (inventory != null && inventory.IsOpen) ||
                (shop != null && shop.IsOpen))
                return false;

            DialogueSession dialogue = FindFirstObjectByType<DialogueSession>();
            if (dialogue != null && dialogue.IsActive) return false;

            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            isOpen = true;

            motorWasEnabled = motor != null && motor.enabled;
            combatWasEnabled = combat != null && combat.enabled;
            abilitiesWasEnabled = abilities != null && abilities.enabled;
            interactorWasEnabled = interactor != null && interactor.enabled;
            settingsWasEnabled = settings != null && settings.enabled;
            mapWasEnabled = worldMap != null && worldMap.enabled;
            diagnosticsWasEnabled = diagnostics != null && diagnostics.enabled;
            craftingWasEnabled = crafting != null && crafting.enabled;
            inventoryWasEnabled = inventory != null && inventory.enabled;
            shopWasEnabled = shop != null && shop.enabled;

            if (motor != null) motor.enabled = false;
            if (combat != null) combat.enabled = false;
            if (abilities != null) abilities.enabled = false;
            if (interactor != null) interactor.enabled = false;
            if (settings != null) settings.enabled = false;
            if (worldMap != null) worldMap.enabled = false;
            if (diagnostics != null) diagnostics.enabled = false;
            if (crafting != null) crafting.enabled = false;
            if (inventory != null) inventory.enabled = false;
            if (shop != null) shop.enabled = false;
            mobileInput?.SetInputBlocked(true);
            return true;
        }

        public void CloseJournal()
        {
            if (!isOpen) return;
            isOpen = false;
            if (motor != null) motor.enabled = motorWasEnabled;
            if (combat != null) combat.enabled = combatWasEnabled;
            if (abilities != null) abilities.enabled = abilitiesWasEnabled;
            if (interactor != null) interactor.enabled = interactorWasEnabled;
            if (settings != null) settings.enabled = settingsWasEnabled;
            if (worldMap != null) worldMap.enabled = mapWasEnabled;
            if (diagnostics != null) diagnostics.enabled = diagnosticsWasEnabled;
            if (crafting != null) crafting.enabled = craftingWasEnabled;
            if (inventory != null) inventory.enabled = inventoryWasEnabled;
            if (shop != null) shop.enabled = shopWasEnabled;
            mobileInput?.SetInputBlocked(false);
            Time.timeScale = previousTimeScale;
        }

        private void Update()
        {
            if (isOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                CloseJournal();
        }

        private void OnDisable()
        {
            if (isOpen) CloseJournal();
        }

        private void OnGUI()
        {
            if (PremiumInventoryJournalCanvasView.IsActive) return;
            Rect screenSafe = Screen.safeArea;
            Rect safe = new Rect(screenSafe.x, Screen.height - screenSafe.yMax,
                screenSafe.width, screenSafe.height);

            if (!isOpen &&
                (settings == null || (!settings.IsPaused && !settings.IsSettingsOpen)) &&
                (worldMap == null || !worldMap.IsOpen) &&
                (diagnostics == null || !diagnostics.IsVisible) &&
                (crafting == null || !crafting.IsOpen) &&
                (inventory == null || !inventory.IsOpen) &&
                (shop == null || !shop.IsOpen))
            {
                if (GUI.Button(new Rect(safe.x + 12f, safe.y + 214f, 116f, 38f),
                    GameLocale.ForDisplay(GameLocale.Text("دفتر المهام", "Quest Journal"))))
                    OpenJournal();
            }

            if (!isOpen) return;
            EnsureStyles();
            GameLocale.ApplyTextAlignment(titleStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            GameLocale.ApplyTextAlignment(lineStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float width = Mathf.Min(560f, safe.width - 24f);
            float height = Mathf.Min(620f, safe.height - 24f);
            Rect panel = new Rect(safe.center.x - width * 0.5f,
                safe.center.y - height * 0.5f, width, height);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? panel.x + 112f : panel.x + 18f, panel.y + 12f, width - 130f, 34f),
                GameLocale.ForDisplay(GameLocale.Text("دفتر الرحلة", "Journey Journal")), titleStyle);
            if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? panel.x + 18f : panel.xMax - 94f, panel.y + 12f, 76f, 32f),
                GameLocale.ForDisplay(GameLocale.Text("إغلاق", "Close"))))
            {
                CloseJournal();
                return;
            }

            string[] entries = questLog != null ? questLog.GetJournalLines() : System.Array.Empty<string>();
            Rect view = new Rect(panel.x + 10f, panel.y + 58f, width - 20f, height - 72f);
            float rowHeight = Mathf.Clamp(Screen.height / 32f, 18f, 30f);
            Rect content = new Rect(0f, 0f, view.width - 24f,
                Mathf.Max(view.height, entries.Length * rowHeight + 12f));
            scrollPosition = GUI.BeginScrollView(view, scrollPosition, content);
            float y = 6f;
            for (int index = 0; index < entries.Length; index++)
            {
                string line = entries[index];
                if (string.IsNullOrEmpty(line))
                {
                    y += rowHeight * 0.45f;
                    continue;
                }
                bool isHeading = !line.StartsWith("• ") && !line.StartsWith("✓ ");
                GUI.Label(new Rect(GameLocale.IsRightToLeft ? 12f : 16f, y, content.width - 28f, rowHeight * 1.5f),
                    GameLocale.ForDisplay(line), isHeading ? titleStyle : lineStyle);
                y += rowHeight * (isHeading ? 1.45f : 1.2f);
            }
            GUI.EndScrollView();
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 43, 13, 20),
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.86f, 0.91f, 1f) },
                wordWrap = true
            };
            lineStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 58, 10, 16),
                normal = { textColor = Color.white },
                wordWrap = true
            };
        }
    }
}