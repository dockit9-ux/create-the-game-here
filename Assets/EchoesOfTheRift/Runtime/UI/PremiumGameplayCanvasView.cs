using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using RTLTMPro;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Bosses;
using EchoesOfTheRift.Crafting;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.NPCs;
using EchoesOfTheRift.Player;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.Settings;
using EchoesOfTheRift.Shops;
using EchoesOfTheRift.Transformations;
using EchoesOfTheRift.World;
using EchoesOfTheRift.Diagnostics;

namespace EchoesOfTheRift.UI
{
    [DisallowMultipleComponent]
    public sealed class PremiumGameplayCanvasView : MonoBehaviour
    {
        public static bool IsActive { get; private set; }

        [Header("Gameplay systems")]
        [SerializeField] private CombatHealth health;
        [SerializeField] private EnergyResource energy;
        [SerializeField] private StaminaResource stamina;
        [SerializeField] private TransformationController transformations;
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private QuestLog questLog;
        [SerializeField] private PlayerAbilityCaster abilities;
        [SerializeField] private DialogueSession dialogue;
        [SerializeField] private PlayerCombatController combat;
        [SerializeField] private LockOnTargeting targetLock;
        [SerializeField] private MobileTouchInput mobileInput;
        [SerializeField] private GameSettingsController settings;
        [SerializeField] private WorldMapController worldMap;
        [SerializeField] private PlayerInventoryOverlay inventory;
        [SerializeField] private QuestJournalOverlay journal;
        [SerializeField] private PerformanceDiagnosticsOverlay diagnostics;
        [SerializeField] private PlayerSaveController saveController;
        [SerializeField] private WorldRegionLoader regionLoader;
        [SerializeField] private PlayerCraftingController crafting;
        [SerializeField] private PlayerEquipmentShopController shop;
        [SerializeField] private BossBrain trackedBoss;

        private CanvasGroup canvasGroup;
        private RectTransform safeArea;
        private Image healthFill, energyFill, staminaFill, formFill, bossFill, targetFill, chargeFill;
        private RTLTextMeshPro healthText, energyText, staminaText, formText;
        private RTLTextMeshPro objectiveText, interactionText, bossText, targetText, chargeText, abilityText;
        private RTLTextMeshPro dialogueSpeakerText, dialogueBodyText, dialogueChoiceText;
        private GameObject dialoguePanel;
        private GameObject pauseOverlay, settingsOverlay;
        private GameObject milestoneToastRoot;
        private RTLTextMeshPro milestoneToastText;
        private TransformationController subscribedTransformations;
        private float milestoneToastUntil;
        private RectTransform joystickRoot, joystickKnob;
        private Image joystickBaseImage;
        private Image[] touchActionImages = new Image[11];
        private RTLTextMeshPro[] touchActionLabels = new RTLTextMeshPro[11];
        private readonly bool[] touchPressed = new bool[11];
        private readonly string[] actionArabic =
        {
            "هجوم", "ثقيل", "قفز", "تفادٍ", "صد", "تحوّل",
            "قفل", "تبديل", "ثانوي", "قدرة", "تفاعل"
        };
        private readonly string[] actionEnglish =
        {
            "ATK", "HEAVY", "JUMP", "DODGE", "GUARD", "FORM",
            "LOCK", "CYCLE", "ALT", "SKILL", "USE"
        };
        private readonly Vector2[] actionAnchors =
        {
            new Vector2(0.91f, 0.18f), new Vector2(0.77f, 0.18f),
            new Vector2(0.93f, 0.50f), new Vector2(0.77f, 0.50f),
            new Vector2(0.63f, 0.18f), new Vector2(0.63f, 0.50f),
            new Vector2(0.78f, 0.71f), new Vector2(0.63f, 0.71f),
            new Vector2(0.93f, 0.71f), new Vector2(0.93f, 0.86f),
            new Vector2(0.78f, 0.86f)
        };
        private float introTime;
        private float refreshAt;
        private float nextBossSearchAt;
        private bool settingsPanelOpen;

        private void OnEnable()
        {
            IsActive = true;
            BindTransformationEvents();
        }

        private void OnDisable()
        {
            IsActive = false;
            UnbindTransformationEvents();
            if (mobileInput != null) mobileInput.SetInputBlocked(false);
        }

        private void Awake()
        {
            ResolveReferences();
            BuildInterface();
        }

        private void Start()
        {
            introTime = Time.unscaledTime;
            RefreshInterface();
        }

        public void Configure(CombatHealth actorHealth, EnergyResource actorEnergy,
            StaminaResource actorStamina, TransformationController formController,
            PlayerInteractor playerInteractor, QuestLog activeQuestLog,
            PlayerAbilityCaster abilityCaster, DialogueSession dialogueSession,
            PlayerCombatController playerCombat, LockOnTargeting lockTarget,
            MobileTouchInput touchRouter, GameSettingsController gameSettings,
            WorldMapController map, PlayerInventoryOverlay inventoryPanel,
            QuestJournalOverlay questJournal, PerformanceDiagnosticsOverlay performance,
            PlayerSaveController save, WorldRegionLoader loader)
        {
            health = actorHealth;
            energy = actorEnergy;
            stamina = actorStamina;
            transformations = formController;
            interactor = playerInteractor;
            questLog = activeQuestLog;
            abilities = abilityCaster;
            dialogue = dialogueSession;
            combat = playerCombat;
            targetLock = lockTarget;
            mobileInput = touchRouter;
            settings = gameSettings;
            worldMap = map;
            inventory = inventoryPanel;
            journal = questJournal;
            diagnostics = performance;
            saveController = save;
            regionLoader = loader;
            BindTransformationEvents();
        }

        private void BindTransformationEvents()
        {
            if (subscribedTransformations == transformations) return;
            UnbindTransformationEvents();
            subscribedTransformations = transformations;
            if (isActiveAndEnabled && subscribedTransformations != null)
                subscribedTransformations.FormUnlocked += HandleTransformationUnlocked;
        }

        private void UnbindTransformationEvents()
        {
            if (subscribedTransformations != null)
                subscribedTransformations.FormUnlocked -= HandleTransformationUnlocked;
            subscribedTransformations = null;
        }

        private void HandleTransformationUnlocked(TransformationDefinition definition)
        {
            if (definition == null || milestoneToastText == null || milestoneToastRoot == null)
                return;

            milestoneToastText.text = PremiumCanvasUIFactory.Localized(
                "تم فتح تحول جديد: ", "NEW TRANSFORMATION UNLOCKED: ") + definition.DisplayName;
            milestoneToastUntil = Time.unscaledTime + 5.5f;
            milestoneToastRoot.SetActive(true);
        }

        private void ResolveReferences()
        {
            if (health == null) health = FindFirstObjectByType<CombatHealth>();
            if (energy == null) energy = FindFirstObjectByType<EnergyResource>();
            if (stamina == null) stamina = FindFirstObjectByType<StaminaResource>();
            if (transformations == null) transformations = FindFirstObjectByType<TransformationController>();
            if (interactor == null) interactor = FindFirstObjectByType<PlayerInteractor>();
            if (questLog == null) questLog = FindFirstObjectByType<QuestLog>();
            if (abilities == null) abilities = FindFirstObjectByType<PlayerAbilityCaster>();
            if (dialogue == null) dialogue = FindFirstObjectByType<DialogueSession>();
            if (combat == null) combat = FindFirstObjectByType<PlayerCombatController>();
            if (targetLock == null) targetLock = FindFirstObjectByType<LockOnTargeting>();
            if (mobileInput == null) mobileInput = FindFirstObjectByType<MobileTouchInput>();
            if (settings == null) settings = FindFirstObjectByType<GameSettingsController>();
            if (worldMap == null) worldMap = FindFirstObjectByType<WorldMapController>();
            if (inventory == null) inventory = FindFirstObjectByType<PlayerInventoryOverlay>();
            if (journal == null) journal = FindFirstObjectByType<QuestJournalOverlay>();
            if (diagnostics == null) diagnostics = FindFirstObjectByType<PerformanceDiagnosticsOverlay>();
            if (saveController == null) saveController = FindFirstObjectByType<PlayerSaveController>();
            if (regionLoader == null) regionLoader = FindFirstObjectByType<WorldRegionLoader>();
            if (crafting == null) crafting = FindFirstObjectByType<PlayerCraftingController>();
            if (shop == null) shop = FindFirstObjectByType<PlayerEquipmentShopController>();
        }

        private void BuildInterface()
        {
            PremiumCanvasUIFactory.CreateCanvas(transform, "EOTR Premium Gameplay Canvas", 30,
                out safeArea, out canvasGroup);

            Image statusPanel = PremiumCanvasUIFactory.CreatePanel(safeArea, "Vitals Glass Panel",
                new Vector2(0.02f, 0.78f), new Vector2(0.285f, 0.98f),
                Vector2.zero, Vector2.zero, new Color(0.025f, 0.045f, 0.085f, 0.83f),
                false, true);
            PremiumCanvasUIFactory.CreateText(statusPanel.transform, "Vitals Header",
                "حالة المسافر", "TRAVELER STATUS",
                new Vector2(0.06f, 0.86f), new Vector2(0.94f, 0.99f),
                Vector2.zero, Vector2.zero, 17f,
                new Color(0.78f, 0.71f, 0.96f), TextAlignmentOptions.Center, FontStyles.Bold);

            healthText = CreateVitalRow(statusPanel.transform, "Health", "الصحة", "HEALTH", 0.69f);
            healthFill = CreateBar(statusPanel.transform, "Health Bar", 0.64f,
                new Color(0.88f, 0.26f, 0.32f));
            energyText = CreateVitalRow(statusPanel.transform, "Energy", "الطاقة", "ENERGY", 0.49f);
            energyFill = CreateBar(statusPanel.transform, "Energy Bar", 0.44f,
                new Color(0.22f, 0.72f, 0.96f));
            staminaText = CreateVitalRow(statusPanel.transform, "Stamina", "التحمل", "STAMINA", 0.29f);
            staminaFill = CreateBar(statusPanel.transform, "Stamina Bar", 0.24f,
                new Color(0.94f, 0.72f, 0.28f));
            formText = CreateVitalRow(statusPanel.transform, "Transformation", "التحول", "FORM", 0.09f);
            formFill = CreateBar(statusPanel.transform, "Transformation Bar", 0.04f,
                new Color(0.72f, 0.40f, 0.94f));

            Image objectivePanel = PremiumCanvasUIFactory.CreatePanel(safeArea, "Objective Glass Panel",
                new Vector2(0.315f, 0.885f), new Vector2(0.59f, 0.975f),
                Vector2.zero, Vector2.zero, new Color(0.025f, 0.045f, 0.085f, 0.76f),
                false, true);
            PremiumCanvasUIFactory.CreateText(objectivePanel.transform, "Objective Header",
                "الهدف الحالي", "CURRENT OBJECTIVE",
                new Vector2(0.05f, 0.65f), new Vector2(0.95f, 0.98f),
                Vector2.zero, Vector2.zero, 15f,
                new Color(0.78f, 0.71f, 0.96f), TextAlignmentOptions.Center, FontStyles.Bold);
            objectiveText = PremiumCanvasUIFactory.CreateText(objectivePanel.transform, "Objective Value",
                "استكشف العالم", "Explore the world",
                new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.68f),
                Vector2.zero, Vector2.zero, 18f,
                Color.white, TextAlignmentOptions.Center);

            BuildMilestoneToast();
            BuildUtilityButtons();
            BuildBossAndTargetBars();
            BuildInteractionAndChargePanels();
            BuildTouchVisuals();
            BuildPausePanel();
            BuildSettingsPanel();
        }

        private RTLTextMeshPro CreateVitalRow(Transform parent, string name,
            string arabic, string english, float y)
        {
            return PremiumCanvasUIFactory.CreateText(parent, name + " Label",
                arabic + "  100%", english + "  100%",
                new Vector2(0.06f, y), new Vector2(0.94f, y + 0.14f),
                Vector2.zero, Vector2.zero, 15f,
                new Color(0.93f, 0.94f, 0.99f), TextAlignmentOptions.Center);
        }

        private Image CreateBar(Transform parent, string name, float y, Color color)
        {
            Image back = PremiumCanvasUIFactory.CreatePanel(parent, name + " Background",
                new Vector2(0.08f, y), new Vector2(0.92f, y + 0.075f),
                Vector2.zero, Vector2.zero, new Color(0.015f, 0.025f, 0.05f, 0.96f));
            RectTransform fillRect = PremiumCanvasUIFactory.CreateRect(back.transform,
                name + " Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image fill = fillRect.gameObject.AddComponent<Image>();
            fill.sprite = GetBarSprite();
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.color = color;
            fill.raycastTarget = false;
            return fill;
        }

        private void BuildMilestoneToast()
        {
            Image panel = PremiumCanvasUIFactory.CreatePanel(safeArea,
                "Transformation Unlock Milestone Toast",
                new Vector2(0.29f, 0.785f), new Vector2(0.71f, 0.865f),
                Vector2.zero, Vector2.zero,
                new Color(0.075f, 0.045f, 0.13f, 0.96f), true, true);
            milestoneToastRoot = panel.gameObject;
            milestoneToastText = PremiumCanvasUIFactory.CreateText(panel.transform,
                "Transformation Unlock Milestone Message",
                "تم فتح تحول جديد", "NEW TRANSFORMATION UNLOCKED",
                new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f),
                Vector2.zero, Vector2.zero, 19f,
                new Color(0.96f, 0.88f, 1f), TextAlignmentOptions.Center,
                FontStyles.Bold);
            milestoneToastRoot.SetActive(false);
        }

        private void BuildUtilityButtons()
        {
            PremiumCanvasUIFactory.CreateButton(safeArea, "Open Map",
                "الخريطة", "MAP", new Vector2(0.605f, 0.91f), new Vector2(0.695f, 0.98f),
                Vector2.zero, Vector2.zero, () => worldMap?.OpenMap());
            PremiumCanvasUIFactory.CreateButton(safeArea, "Open Inventory",
                "الحقيبة", "BAG", new Vector2(0.705f, 0.91f), new Vector2(0.795f, 0.98f),
                Vector2.zero, Vector2.zero, () => inventory?.OpenInventory());
            PremiumCanvasUIFactory.CreateButton(safeArea, "Open Journal",
                "المهام", "QUEST", new Vector2(0.805f, 0.91f), new Vector2(0.895f, 0.98f),
                Vector2.zero, Vector2.zero, () => journal?.OpenJournal());
            PremiumCanvasUIFactory.CreateButton(safeArea, "Pause Game",
                "إيقاف", "PAUSE", new Vector2(0.905f, 0.91f), new Vector2(0.985f, 0.98f),
                Vector2.zero, Vector2.zero, OpenPause);
            PremiumCanvasUIFactory.CreateButton(safeArea, "Open Diagnostics",
                "الأداء", "PERF", new Vector2(0.02f, 0.705f), new Vector2(0.125f, 0.77f),
                Vector2.zero, Vector2.zero,
                () =>
                {
                    if (diagnostics != null) diagnostics.SetVisible(!diagnostics.IsVisible);
                });
        }

        private void BuildBossAndTargetBars()
        {
            Image bossPanel = PremiumCanvasUIFactory.CreatePanel(safeArea, "Boss Vitals Panel",
                new Vector2(0.34f, 0.785f), new Vector2(0.68f, 0.865f),
                Vector2.zero, Vector2.zero, new Color(0.025f, 0.035f, 0.07f, 0.82f),
                false, true);
            bossText = PremiumCanvasUIFactory.CreateText(bossPanel.transform, "Boss Name",
                "", "", new Vector2(0.03f, 0.55f), new Vector2(0.97f, 0.98f),
                Vector2.zero, Vector2.zero, 17f, Color.white,
                TextAlignmentOptions.Center, FontStyles.Bold);
            Image bossBack = PremiumCanvasUIFactory.CreatePanel(bossPanel.transform, "Boss Bar Background",
                new Vector2(0.05f, 0.13f), new Vector2(0.95f, 0.42f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.02f, 0.035f, 1f));
            RectTransform bossRect = PremiumCanvasUIFactory.CreateRect(bossBack.transform, "Boss Bar Fill",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bossFill = bossRect.gameObject.AddComponent<Image>();
            bossFill.sprite = GetBarSprite();
            bossFill.type = Image.Type.Filled;
            bossFill.fillMethod = Image.FillMethod.Horizontal;
            bossFill.color = new Color(0.86f, 0.15f, 0.28f, 1f);
            bossFill.raycastTarget = false;
            bossPanel.gameObject.SetActive(false);

            Image targetPanel = PremiumCanvasUIFactory.CreatePanel(safeArea, "Lock Target Panel",
                new Vector2(0.72f, 0.79f), new Vector2(0.98f, 0.875f),
                Vector2.zero, Vector2.zero, new Color(0.025f, 0.045f, 0.085f, 0.82f),
                false, true);
            targetText = PremiumCanvasUIFactory.CreateText(targetPanel.transform, "Lock Target Name",
                "", "", new Vector2(0.04f, 0.56f), new Vector2(0.96f, 0.98f),
                Vector2.zero, Vector2.zero, 16f, Color.white, TextAlignmentOptions.Center);
            Image targetBack = PremiumCanvasUIFactory.CreatePanel(targetPanel.transform, "Target Bar Background",
                new Vector2(0.05f, 0.13f), new Vector2(0.95f, 0.40f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.02f, 0.035f, 1f));
            RectTransform targetRect = PremiumCanvasUIFactory.CreateRect(targetBack.transform,
                "Target Bar Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            targetFill = targetRect.gameObject.AddComponent<Image>();
            targetFill.sprite = GetBarSprite();
            targetFill.type = Image.Type.Filled;
            targetFill.fillMethod = Image.FillMethod.Horizontal;
            targetFill.color = new Color(0.97f, 0.49f, 0.22f, 1f);
            targetFill.raycastTarget = false;
            targetPanel.gameObject.SetActive(false);
        }

        private void BuildInteractionAndChargePanels()
        {
            Image promptPanel = PremiumCanvasUIFactory.CreatePanel(safeArea, "Interaction Prompt Panel",
                new Vector2(0.31f, 0.37f), new Vector2(0.69f, 0.445f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.04f, 0.075f, 0.90f),
                false, true);
            interactionText = PremiumCanvasUIFactory.CreateText(promptPanel.transform,
                "Interaction Prompt", "", "",
                new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f),
                Vector2.zero, Vector2.zero, 20f, Color.white, TextAlignmentOptions.Center);
            promptPanel.gameObject.SetActive(false);

            Image chargePanel = PremiumCanvasUIFactory.CreatePanel(safeArea, "Heavy Charge Panel",
                new Vector2(0.36f, 0.74f), new Vector2(0.64f, 0.785f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.035f, 0.07f, 0.82f));
            chargeText = PremiumCanvasUIFactory.CreateText(chargePanel.transform, "Charge Heading",
                "شحن الضربة", "HEAVY CHARGE",
                new Vector2(0.03f, 0.55f), new Vector2(0.97f, 0.98f),
                Vector2.zero, Vector2.zero, 15f, Color.white, TextAlignmentOptions.Center);
            Image chargeBack = PremiumCanvasUIFactory.CreatePanel(chargePanel.transform, "Charge Background",
                new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.42f),
                Vector2.zero, Vector2.zero, new Color(0.01f, 0.015f, 0.03f, 1f));
            RectTransform chargeRect = PremiumCanvasUIFactory.CreateRect(chargeBack.transform, "Charge Fill",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            chargeFill = chargeRect.gameObject.AddComponent<Image>();
            chargeFill.sprite = GetBarSprite();
            chargeFill.type = Image.Type.Filled;
            chargeFill.fillMethod = Image.FillMethod.Horizontal;
            chargeFill.color = new Color(0.96f, 0.47f, 0.17f, 1f);
            chargeFill.raycastTarget = false;
            chargePanel.gameObject.SetActive(false);

            Image secondaryPanel = PremiumCanvasUIFactory.CreatePanel(safeArea, "Ability Name Panel",
                new Vector2(0.73f, 0.70f), new Vector2(0.98f, 0.755f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.035f, 0.07f, 0.78f));
            abilityText = PremiumCanvasUIFactory.CreateText(secondaryPanel.transform, "Ability Name",
                "", "", new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f),
                Vector2.zero, Vector2.zero, 15f, Color.white, TextAlignmentOptions.Center);
            secondaryPanel.gameObject.SetActive(false);

            BuildDialoguePanel();
        }

        private void BuildDialoguePanel()
        {
            RectTransform overlay = PremiumCanvasUIFactory.CreateRect(safeArea,
                "NPC Dialogue Overlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image shade = overlay.gameObject.AddComponent<Image>();
            shade.color = new Color(0.004f, 0.009f, 0.022f, 0.76f);
            shade.raycastTarget = true;

            Image panel = PremiumCanvasUIFactory.CreatePanel(overlay, "NPC Dialogue Glass Panel",
                new Vector2(0.12f, 0.10f), new Vector2(0.88f, 0.47f),
                Vector2.zero, Vector2.zero, new Color(0.025f, 0.045f, 0.085f, 0.99f),
                true, true);
            dialogueSpeakerText = PremiumCanvasUIFactory.CreateText(panel.transform, "NPC Speaker",
                "", "", new Vector2(0.06f, 0.80f), new Vector2(0.94f, 0.97f),
                Vector2.zero, Vector2.zero, 23f, new Color(0.84f, 0.74f, 1f),
                TextAlignmentOptions.Center, FontStyles.Bold);
            dialogueBodyText = PremiumCanvasUIFactory.CreateText(panel.transform, "NPC Dialogue Body",
                "", "", new Vector2(0.06f, 0.38f), new Vector2(0.94f, 0.80f),
                Vector2.zero, Vector2.zero, 20f, Color.white, TextAlignmentOptions.Center);
            dialogueChoiceText = PremiumCanvasUIFactory.CreateText(panel.transform, "NPC Quest Choice",
                "", "", new Vector2(0.06f, 0.25f), new Vector2(0.94f, 0.40f),
                Vector2.zero, Vector2.zero, 17f, new Color(0.84f, 0.86f, 0.95f),
                TextAlignmentOptions.Center);

            PremiumCanvasUIFactory.CreateButton(panel.transform, "Accept NPC Quest",
                "قبول المهمة", "ACCEPT QUEST",
                new Vector2(0.06f, 0.05f), new Vector2(0.34f, 0.22f),
                Vector2.zero, Vector2.zero, () => dialogue?.AcceptQuest(), true);
            PremiumCanvasUIFactory.CreateButton(panel.transform, "Advance NPC Dialogue",
                "التالي", "NEXT",
                new Vector2(0.37f, 0.05f), new Vector2(0.63f, 0.22f),
                Vector2.zero, Vector2.zero, () => dialogue?.Advance());
            PremiumCanvasUIFactory.CreateButton(panel.transform, "Close NPC Dialogue",
                "إغلاق", "CLOSE",
                new Vector2(0.66f, 0.05f), new Vector2(0.94f, 0.22f),
                Vector2.zero, Vector2.zero, () => dialogue?.Close());
            dialoguePanel = overlay.gameObject;
            dialoguePanel.SetActive(false);
        }

        private void BuildTouchVisuals()
        {
            joystickRoot = PremiumCanvasUIFactory.CreateRect(safeArea, "Virtual Joystick Visual",
                ToSafeAreaAnchor(new Vector2(0.19f, 0.25f)), ToSafeAreaAnchor(new Vector2(0.19f, 0.25f)),
                new Vector2(-76f, -76f), new Vector2(76f, 76f));
            joystickBaseImage = joystickRoot.gameObject.AddComponent<Image>();
            joystickBaseImage.sprite = GetCircleSprite();
            joystickBaseImage.color = new Color(0.23f, 0.32f, 0.47f, 0.34f);
            joystickBaseImage.raycastTarget = false;
            Outline baseOutline = joystickRoot.gameObject.AddComponent<Outline>();
            baseOutline.effectColor = new Color(0.78f, 0.85f, 1f, 0.45f);
            baseOutline.effectDistance = new Vector2(2f, -2f);

            joystickKnob = PremiumCanvasUIFactory.CreateRect(joystickRoot, "Virtual Joystick Knob",
                new Vector2(0.32f, 0.32f), new Vector2(0.68f, 0.68f),
                Vector2.zero, Vector2.zero);
            Image knobImage = joystickKnob.gameObject.AddComponent<Image>();
            knobImage.sprite = GetCircleSprite();
            knobImage.color = new Color(0.88f, 0.92f, 1f, 0.74f);
            knobImage.raycastTarget = false;

            for (int i = 0; i < touchActionImages.Length; i++)
            {
                int actionIndex = i;
                Vector2 anchor = actionAnchors[i];
                float size = i == 0 || i == 1 || i == 2 || i == 3 ? 0.064f : 0.055f;
                RectTransform rect = PremiumCanvasUIFactory.CreateRect(safeArea,
                    "Touch Action " + i, new Vector2(anchor.x - size * 0.5f, anchor.y - size * 0.5f),
                    new Vector2(anchor.x + size * 0.5f, anchor.y + size * 0.5f),
                    Vector2.zero, Vector2.zero);
                Image image = rect.gameObject.AddComponent<Image>();
                image.sprite = GetCircleSprite();
                image.color = new Color(0.15f, 0.24f, 0.39f, 0.42f);
                image.raycastTarget = false;
                Outline outline = rect.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.74f, 0.82f, 1f, 0.56f);
                outline.effectDistance = new Vector2(1.3f, -1.3f);
                touchActionImages[actionIndex] = image;

                touchActionLabels[actionIndex] = PremiumCanvasUIFactory.CreateText(rect,
                    "Touch Action Label " + i, actionArabic[i], actionEnglish[i],
                    new Vector2(0.03f, 0.03f), new Vector2(0.97f, 0.97f),
                    Vector2.zero, Vector2.zero, i < 4 ? 12f : 10f,
                    Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            }

            for (int i = 0; i < touchActionImages.Length; i++)
            {
                touchActionImages[i].transform.localScale = Vector3.one;
                touchActionImages[i].gameObject.SetActive(true);
            }
        }

        private void BuildPausePanel()
        {
            pauseOverlay = BuildOverlay("Pause Menu Overlay", out RectTransform panel);
            PremiumCanvasUIFactory.CreateText(panel, "Pause Title",
                "توقف مؤقت", "PAUSED",
                new Vector2(0.08f, 0.76f), new Vector2(0.92f, 0.93f),
                Vector2.zero, Vector2.zero, 34f, Color.white,
                TextAlignmentOptions.Center, FontStyles.Bold);
            PremiumCanvasUIFactory.CreateButton(panel, "Resume Game",
                "العودة للرحلة", "RESUME",
                new Vector2(0.18f, 0.58f), new Vector2(0.82f, 0.70f),
                Vector2.zero, Vector2.zero, ClosePause, true);
            PremiumCanvasUIFactory.CreateButton(panel, "Open Settings",
                "الإعدادات", "SETTINGS",
                new Vector2(0.18f, 0.43f), new Vector2(0.82f, 0.55f),
                Vector2.zero, Vector2.zero, OpenSettings);
            PremiumCanvasUIFactory.CreateButton(panel, "Save And Return",
                "حفظ والعودة للقائمة", "SAVE & RETURN TO MENU",
                new Vector2(0.18f, 0.28f), new Vector2(0.82f, 0.40f),
                Vector2.zero, Vector2.zero, ReturnToMainMenu);
            PremiumCanvasUIFactory.CreateButton(panel, "Close Pause",
                "إغلاق", "CLOSE",
                new Vector2(0.32f, 0.11f), new Vector2(0.68f, 0.22f),
                Vector2.zero, Vector2.zero, ClosePause);
        }

        private void BuildSettingsPanel()
        {
            settingsOverlay = BuildOverlay("Gameplay Settings Overlay", out RectTransform panel);
            PremiumCanvasUIFactory.CreateText(panel, "Gameplay Settings Title",
                "إعدادات الرحلة", "JOURNEY SETTINGS",
                new Vector2(0.08f, 0.83f), new Vector2(0.92f, 0.95f),
                Vector2.zero, Vector2.zero, 30f, Color.white,
                TextAlignmentOptions.Center, FontStyles.Bold);
            PremiumCanvasUIFactory.CreateText(panel, "Graphics Preset Label",
                "جودة الرسوم", "GRAPHICS QUALITY",
                new Vector2(0.08f, 0.68f), new Vector2(0.92f, 0.77f),
                Vector2.zero, Vector2.zero, 17f,
                new Color(0.8f, 0.73f, 0.96f), TextAlignmentOptions.Center);
            PremiumCanvasUIFactory.CreateButton(panel, "Performance Quality",
                "أداء", "PERFORMANCE",
                new Vector2(0.08f, 0.57f), new Vector2(0.34f, 0.66f),
                Vector2.zero, Vector2.zero, () => settings?.SetQualityPreset(MobileQualityPreset.Performance));
            PremiumCanvasUIFactory.CreateButton(panel, "Balanced Quality",
                "متوازن", "BALANCED",
                new Vector2(0.37f, 0.57f), new Vector2(0.63f, 0.66f),
                Vector2.zero, Vector2.zero, () => settings?.SetQualityPreset(MobileQualityPreset.Balanced));
            PremiumCanvasUIFactory.CreateButton(panel, "High Quality",
                "عالٍ", "HIGH",
                new Vector2(0.66f, 0.57f), new Vector2(0.92f, 0.66f),
                Vector2.zero, Vector2.zero, () => settings?.SetQualityPreset(MobileQualityPreset.High));
            PremiumCanvasUIFactory.CreateButton(panel, "30 FPS",
                "30 إطار", "30 FPS",
                new Vector2(0.08f, 0.44f), new Vector2(0.45f, 0.53f),
                Vector2.zero, Vector2.zero, () => settings?.SetTargetFrameRate(30));
            PremiumCanvasUIFactory.CreateButton(panel, "60 FPS",
                "60 إطار", "60 FPS",
                new Vector2(0.55f, 0.44f), new Vector2(0.92f, 0.53f),
                Vector2.zero, Vector2.zero, () => settings?.SetTargetFrameRate(60));
            PremiumCanvasUIFactory.CreateText(panel, "Touch Controls Label",
                "حجم أدوات اللمس", "TOUCH CONTROL SIZE",
                new Vector2(0.08f, 0.31f), new Vector2(0.34f, 0.39f),
                Vector2.zero, Vector2.zero, 16f, Color.white, TextAlignmentOptions.Center);
            PremiumCanvasUIFactory.CreateSlider(panel, "Touch Control Scale",
                new Vector2(0.38f, 0.31f), new Vector2(0.92f, 0.39f),
                Vector2.zero, Vector2.zero, 0.7f, 1.35f,
                settings != null ? settings.ControlScale : 1f,
                value => settings?.SetControlScale(value));
            PremiumCanvasUIFactory.CreateButton(panel, "Settings Close",
                "حفظ وإغلاق", "SAVE & CLOSE",
                new Vector2(0.25f, 0.10f), new Vector2(0.75f, 0.21f),
                Vector2.zero, Vector2.zero, () =>
                {
                    settings?.SaveSettings();
                    settingsPanelOpen = false;
                    settings?.CloseSettings();
                    settingsOverlay.SetActive(false);
                }, true);
        }

        private GameObject BuildOverlay(string name, out RectTransform contentRoot)
        {
            RectTransform overlay = PremiumCanvasUIFactory.CreateRect(safeArea, name,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image shade = overlay.gameObject.AddComponent<Image>();
            shade.color = new Color(0.004f, 0.009f, 0.022f, 0.82f);
            shade.raycastTarget = true;
            RectTransform panel = PremiumCanvasUIFactory.CreateRect(overlay, name + " Glass Panel",
                new Vector2(0.25f, 0.13f), new Vector2(0.75f, 0.87f),
                Vector2.zero, Vector2.zero);
            Image panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.sprite = GetPanelSprite();
            panelImage.type = Image.Type.Sliced;
            panelImage.color = new Color(0.035f, 0.055f, 0.10f, 0.99f);
            panelImage.raycastTarget = true;
            Outline outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.73f, 0.55f, 0.98f, 0.52f);
            outline.effectDistance = new Vector2(2f, -2f);
            outline.useGraphicAlpha = true;
            contentRoot = panel;
            overlay.gameObject.SetActive(false);
            return overlay.gameObject;
        }

        private void OpenPause()
        {
            settings?.PauseGame();
            mobileInput?.SetInputBlocked(true);
            pauseOverlay?.SetActive(true);
        }

        private void ClosePause()
        {
            if (settings != null) settings.ResumeGame();
            settingsPanelOpen = false;
            settingsOverlay?.SetActive(false);
            pauseOverlay?.SetActive(false);
            mobileInput?.SetInputBlocked(false);
        }

        private void OpenSettings()
        {
            settingsPanelOpen = true;
            settings?.OpenSettings();
            pauseOverlay?.SetActive(false);
            settingsOverlay?.SetActive(true);
        }

        private void ReturnToMainMenu()
        {
            if (saveController != null && !saveController.SaveNow(out string error))
                Debug.LogWarning("Could not save before returning to the main menu: " + error);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene("MainMenu", LoadSceneMode.Single);
        }

        private void Update()
        {
            if (safeArea != null) PremiumCanvasUIFactory.ApplySafeArea(safeArea);
            if (canvasGroup != null && canvasGroup.alpha < 1f)
            {
                float progress = Mathf.Clamp01((Time.unscaledTime - introTime) / 0.45f);
                canvasGroup.alpha = Mathf.SmoothStep(0f, 1f, progress);
                canvasGroup.interactable = progress >= 0.8f;
            }

            bool paused = settings != null && settings.IsPaused;
            if (pauseOverlay != null && !settingsPanelOpen)
                pauseOverlay.SetActive(paused);
            if (settingsOverlay != null)
                settingsOverlay.SetActive(settingsPanelOpen);

            if (milestoneToastRoot != null && milestoneToastRoot.activeSelf &&
                Time.unscaledTime >= milestoneToastUntil)
                milestoneToastRoot.SetActive(false);

            if (Time.unscaledTime >= refreshAt)
            {
                refreshAt = Time.unscaledTime + 0.065f;
                RefreshInterface();
            }
        }

        private void LateUpdate()
        {
            UpdateTouchVisuals();
        }

        private void RefreshInterface()
        {
            if (health != null)
            {
                float fraction = health.MaximumHealth > 0f ? health.CurrentHealth / health.MaximumHealth : 0f;
                PremiumCanvasUIFactory.SetBar(healthFill, fraction);
                if (healthText != null)
                    healthText.text = PremiumCanvasUIFactory.Localized("الصحة", "HEALTH") +
                        "  " + Mathf.CeilToInt(health.CurrentHealth) + " / " +
                        Mathf.CeilToInt(health.MaximumHealth);
            }

            if (energy != null)
            {
                float fraction = energy.Maximum > 0f ? energy.Current / energy.Maximum : 0f;
                PremiumCanvasUIFactory.SetBar(energyFill, fraction);
                if (energyText != null)
                    energyText.text = PremiumCanvasUIFactory.Localized("الطاقة", "ENERGY") +
                        "  " + Mathf.CeilToInt(energy.Current) + " / " +
                        Mathf.CeilToInt(energy.Maximum);
            }

            if (stamina != null)
            {
                PremiumCanvasUIFactory.SetBar(staminaFill, stamina.Normalized);
                if (staminaText != null)
                    staminaText.text = PremiumCanvasUIFactory.Localized("التحمل", "STAMINA") +
                        "  " + Mathf.CeilToInt(stamina.Current) + " / " +
                        Mathf.CeilToInt(stamina.Maximum);
            }

            if (objectiveText != null)
            {
                string objective = questLog != null ? questLog.CurrentObjectiveLine : string.Empty;
                objectiveText.text = string.IsNullOrWhiteSpace(objective)
                    ? PremiumCanvasUIFactory.Localized("استكشف العالم", "Explore the world")
                    : objective;
            }

            if (transformations != null && transformations.IsActive &&
                transformations.CurrentForm != null)
            {
                PremiumCanvasUIFactory.SetBar(formFill, 1f);
                if (formText != null) formText.text = transformations.CurrentForm.DisplayName;
            }
            else
            {
                PremiumCanvasUIFactory.SetBar(formFill, energy != null && energy.Maximum > 0f
                    ? energy.Current / energy.Maximum : 0f);
                if (formText != null)
                    formText.text = PremiumCanvasUIFactory.Localized("طاقة التحول", "FORM ENERGY");
            }

            if (targetLock != null && targetLock.IsLocked && targetLock.LockedHealth != null)
            {
                CombatHealth target = targetLock.LockedHealth;
                targetText.transform.parent.gameObject.SetActive(true);
                targetText.text = target.name;
                PremiumCanvasUIFactory.SetBar(targetFill,
                    target.MaximumHealth > 0f ? target.CurrentHealth / target.MaximumHealth : 0f);
            }
            else if (targetText != null)
            {
                targetText.transform.parent.gameObject.SetActive(false);
            }

            if (trackedBoss != null && trackedBoss.IsDefeated)
                trackedBoss = null;

            if (trackedBoss == null && Time.unscaledTime >= nextBossSearchAt)
            {
                nextBossSearchAt = Time.unscaledTime + 1.5f;
                BossBrain[] bosses = FindObjectsByType<BossBrain>(FindObjectsSortMode.None);
                for (int i = 0; i < bosses.Length; i++)
                {
                    if (bosses[i] != null && !bosses[i].IsDefeated)
                    {
                        trackedBoss = bosses[i];
                        break;
                    }
                }
            }

            if (trackedBoss != null && !trackedBoss.IsDefeated && trackedBoss.Definition != null)
            {
                bossText.transform.parent.gameObject.SetActive(true);
                bossText.text = PremiumCanvasUIFactory.Localized(
                    trackedBoss.Definition.DisplayNameArabic,
                    trackedBoss.Definition.DisplayNameEnglish);
                PremiumCanvasUIFactory.SetBar(bossFill, trackedBoss.HealthFraction);
            }
            else if (bossText != null)
            {
                bossText.transform.parent.gameObject.SetActive(false);
            }

            if (dialoguePanel != null)
            {
                bool showDialogue = dialogue != null && dialogue.IsActive;
                dialoguePanel.SetActive(showDialogue);
                if (showDialogue)
                {
                    if (dialogueSpeakerText != null)
                        dialogueSpeakerText.text = dialogue.SpeakerName;
                    if (dialogueBodyText != null)
                    {
                        string body = dialogue.IsOfferingQuest
                            ? dialogue.CurrentLine
                            : (!string.IsNullOrEmpty(dialogue.ResultMessage)
                                ? dialogue.ResultMessage : dialogue.CurrentLine);
                        dialogueBodyText.text = body ?? string.Empty;
                    }
                    if (dialogueChoiceText != null)
                        dialogueChoiceText.text = dialogue.IsOfferingQuest
                            ? dialogue.QuestChoicePrompt : string.Empty;

                    Transform buttons = dialoguePanel.transform.GetChild(0);
                    for (int child = 0; child < buttons.childCount; child++)
                    {
                        Transform candidate = buttons.GetChild(child);
                        if (candidate.name == "Accept NPC Quest")
                            candidate.gameObject.SetActive(dialogue.IsOfferingQuest);
                        else if (candidate.name == "Advance NPC Dialogue")
                            candidate.gameObject.SetActive(!dialogue.IsOfferingQuest &&
                                string.IsNullOrEmpty(dialogue.ResultMessage));
                        else if (candidate.name == "Close NPC Dialogue")
                            candidate.gameObject.SetActive(dialogue.IsOfferingQuest ||
                                !string.IsNullOrEmpty(dialogue.ResultMessage));
                    }
                }
            }

            if (interactor != null && !string.IsNullOrWhiteSpace(interactor.CurrentPrompt) &&
                (dialogue == null || !dialogue.IsActive))
            {
                interactionText.transform.parent.gameObject.SetActive(true);
                interactionText.text = interactor.CurrentPrompt;
            }
            else if (interactionText != null)
            {
                interactionText.transform.parent.gameObject.SetActive(false);
            }

            bool charging = combat != null && combat.IsHeavyCharging;
            if (chargeText != null)
            {
                chargeText.transform.parent.gameObject.SetActive(charging);
                if (charging)
                {
                    PremiumCanvasUIFactory.SetBar(chargeFill, combat.HeavyChargeProgress);
                    chargeText.text = PremiumCanvasUIFactory.Localized("شحن الضربة الثقيلة", "HEAVY ATTACK CHARGE");
                }
            }

            if (abilityText != null)
            {
                string secondary = abilities != null ? abilities.CurrentSecondaryAbilityName : string.Empty;
                abilityText.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(secondary));
                if (!string.IsNullOrEmpty(secondary))
                    abilityText.text = PremiumCanvasUIFactory.Localized("القدرة: ", "ABILITY: ") + secondary;
            }

        }

        private void UpdateTouchVisuals()
        {
            if (joystickRoot == null) return;
            if (mobileInput == null || !Application.isMobilePlatform)
            {
                joystickRoot.gameObject.SetActive(false);
                for (int i = 0; i < touchActionImages.Length; i++)
                    if (touchActionImages[i] != null)
                        touchActionImages[i].gameObject.SetActive(false);
                return;
            }

            bool showTouchInterface = Application.isMobilePlatform && !IsAnyModalOpen();
            joystickRoot.gameObject.SetActive(showTouchInterface);
            for (int i = 0; i < touchActionImages.Length; i++)
                if (touchActionImages[i] != null)
                    touchActionImages[i].gameObject.SetActive(showTouchInterface);
            if (mobileInput.HasMovementFinger)
            {
                Vector2 origin = mobileInput.MovementOriginPixels;
                Rect safe = Screen.safeArea;
                float x = Mathf.InverseLerp(safe.xMin, safe.xMax, origin.x);
                float y = Mathf.InverseLerp(safe.yMin, safe.yMax, origin.y);
                joystickRoot.anchorMin = joystickRoot.anchorMax = new Vector2(x, y);
            }
            else
            {
                joystickRoot.anchorMin = joystickRoot.anchorMax = ToSafeAreaAnchor(
                    new Vector2(0.19f, 0.25f));
            }

            Vector2 direction = mobileInput.Movement;
            joystickKnob.anchoredPosition = new Vector2(direction.x, direction.y) * 34f;
            UpdateTouchActionColors();
        }

        private void UpdateTouchActionColors()
        {
            if (touchActionImages == null || mobileInput == null) return;
            touchPressed[0] = mobileInput.IsLightHeld;
            touchPressed[1] = mobileInput.IsHeavyHeld;
            touchPressed[2] = mobileInput.IsJumpHeld;
            touchPressed[3] = mobileInput.IsDodgeHeld;
            touchPressed[4] = mobileInput.IsBlockHeld;
            touchPressed[5] = mobileInput.IsTransformHeld;
            touchPressed[6] = mobileInput.IsLockOnHeld;
            touchPressed[7] = mobileInput.IsCycleAbilityHeld;
            touchPressed[8] = mobileInput.IsSecondaryAbilityHeld;
            touchPressed[9] = mobileInput.IsAbilityHeld;
            touchPressed[10] = mobileInput.IsInteractHeld;

            for (int i = 0; i < touchActionImages.Length; i++)
            {
                Image image = touchActionImages[i];
                if (image == null) continue;
                bool isPressed = touchPressed[i];
                image.color = isPressed
                    ? new Color(0.42f, 0.29f, 0.68f, 0.86f)
                    : new Color(0.15f, 0.24f, 0.39f, 0.42f);
                if (touchActionLabels[i] != null)
                    touchActionLabels[i].color = isPressed
                        ? new Color(1f, 0.96f, 1f, 1f)
                        : new Color(0.92f, 0.94f, 1f, 0.84f);
            }
        }

        private Vector2 ToSafeAreaAnchor(Vector2 screenNormalized)
        {
            if (mobileInput != null && mobileInput.IsLeftHandedLayout)
                screenNormalized.x = 1f - screenNormalized.x;
            Rect safe = Screen.safeArea;
            float pixelX = screenNormalized.x * Screen.width;
            float pixelY = screenNormalized.y * Screen.height;
            return new Vector2(
                Mathf.InverseLerp(safe.xMin, safe.xMax, pixelX),
                Mathf.InverseLerp(safe.yMin, safe.yMax, pixelY));
        }

        private bool IsAnyModalOpen()
        {
            return (settings != null && (settings.IsPaused || settings.IsSettingsOpen)) ||
                   (worldMap != null && worldMap.IsOpen) ||
                   (inventory != null && inventory.IsOpen) ||
                   (journal != null && journal.IsOpen) ||
                   (diagnostics != null && diagnostics.IsVisible) ||
                   (dialogue != null && dialogue.IsActive) ||
                   (crafting != null && crafting.IsOpen) ||
                   (shop != null && shop.IsOpen);
        }

        private static Sprite roundedPanelSprite;

        private static Sprite GetPanelSprite()
        {
            if (roundedPanelSprite != null) return roundedPanelSprite;
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                name = "EOTR Gameplay Panel",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[16 * 16];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - 8f) - 5f;
                    float dy = Mathf.Abs(y + 0.5f - 8f) - 5f;
                    float ox = Mathf.Max(0f, dx);
                    float oy = Mathf.Max(0f, dy);
                    float distance = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - 3f;
                    pixels[y * 16 + x] = new Color32(255, 255, 255,
                        (byte)(Mathf.Clamp01(0.5f - distance) * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            roundedPanelSprite = Sprite.Create(texture, new Rect(0f, 0f, 16f, 16f),
                new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(5f, 5f, 5f, 5f));
            roundedPanelSprite.hideFlags = HideFlags.DontSave;
            return roundedPanelSprite;
        }

        private static Sprite GetBarSprite()
        {
            return GetPanelSprite();
        }

        private static Sprite roundedCircleSprite;

        private static Sprite GetCircleSprite()
        {
            if (roundedCircleSprite != null) return roundedCircleSprite;
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "EOTR Touch Circle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((1f - distance) * size * 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            roundedCircleSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f), 100f);
            roundedCircleSprite.hideFlags = HideFlags.DontSave;
            return roundedCircleSprite;
        }
    }
}