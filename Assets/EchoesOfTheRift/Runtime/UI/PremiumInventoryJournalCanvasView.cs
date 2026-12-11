using UnityEngine;
using UnityEngine.UI;
using RTLTMPro;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.UI
{
    /// <summary>
    /// Premium uGUI/TMP presentation for inventory and quest journal.
    /// The existing overlays remain the source of truth for pause/input lifecycle;
    /// this view only replaces their legacy IMGUI rendering.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PremiumInventoryJournalCanvasView : MonoBehaviour
    {
        public static bool IsActive { get; private set; }

        [SerializeField] private PlayerInventory inventoryData;
        [SerializeField] private PlayerInventoryOverlay inventoryOverlay;
        [SerializeField] private QuestLog questLog;
        [SerializeField] private QuestJournalOverlay journalOverlay;

        private RectTransform safeArea;
        private CanvasGroup canvasGroup;
        private GameObject inventoryPanelRoot;
        private GameObject journalPanelRoot;
        private RectTransform inventoryContent;
        private RectTransform journalContent;
        private RTLTextMeshPro inventorySummaryText;
        private RTLTextMeshPro inventoryStatusText;
        private RTLTextMeshPro journalSummaryText;

        private void Awake()
        {
            ResolveReferences();

            PremiumCanvasUIFactory.CreateCanvas(transform,
                "EOTR Premium Inventory and Journal Canvas", 40,
                out safeArea, out canvasGroup);

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }

            BuildInventoryPanel();
            BuildJournalPanel();
            RefreshInventoryRows();
            RefreshJournalRows();
        }

        private void OnEnable()
        {
            IsActive = true;
            Subscribe();
        }

        private void OnDisable()
        {
            IsActive = false;
            Unsubscribe();
        }

        public void Configure(PlayerInventory data, PlayerInventoryOverlay inventoryView,
            QuestLog quests, QuestJournalOverlay journalView)
        {
            Unsubscribe();
            inventoryData = data;
            inventoryOverlay = inventoryView;
            questLog = quests;
            journalOverlay = journalView;
            if (inventoryData == null && inventoryOverlay != null)
                inventoryData = inventoryOverlay.InventoryData;
            Subscribe();
            RefreshInventoryRows();
            RefreshJournalRows();
        }

        private void ResolveReferences()
        {
            if (inventoryOverlay == null)
                inventoryOverlay = FindFirstObjectByType<PlayerInventoryOverlay>();
            if (inventoryData == null && inventoryOverlay != null)
                inventoryData = inventoryOverlay.InventoryData;
            if (inventoryData == null)
                inventoryData = FindFirstObjectByType<PlayerInventory>();
            if (questLog == null)
                questLog = FindFirstObjectByType<QuestLog>();
            if (journalOverlay == null)
                journalOverlay = FindFirstObjectByType<QuestJournalOverlay>();
        }

        private void Subscribe()
        {
            if (inventoryData != null)
                inventoryData.InventoryChanged += HandleInventoryChanged;
            if (questLog != null)
                questLog.ProgressChanged += HandleQuestProgressChanged;
        }

        private void Unsubscribe()
        {
            if (inventoryData != null)
                inventoryData.InventoryChanged -= HandleInventoryChanged;
            if (questLog != null)
                questLog.ProgressChanged -= HandleQuestProgressChanged;
        }

        private void HandleInventoryChanged()
        {
            RefreshInventoryRows();
        }

        private void HandleQuestProgressChanged()
        {
            RefreshJournalRows();
        }

        private void Update()
        {
            if (safeArea != null)
                PremiumCanvasUIFactory.ApplySafeArea(safeArea);

            bool inventoryOpen = inventoryOverlay != null && inventoryOverlay.IsOpen;
            bool journalOpen = journalOverlay != null && journalOverlay.IsOpen;

            if (inventoryPanelRoot != null && inventoryPanelRoot.activeSelf != inventoryOpen)
            {
                inventoryPanelRoot.SetActive(inventoryOpen);
                if (inventoryOpen) RefreshInventoryRows();
            }

            if (journalPanelRoot != null && journalPanelRoot.activeSelf != journalOpen)
            {
                journalPanelRoot.SetActive(journalOpen);
                if (journalOpen) RefreshJournalRows();
            }
        }

        private void BuildInventoryPanel()
        {
            inventoryPanelRoot = BuildPanel(
                "Inventory Canvas Overlay",
                "حقيبة المسافر", "TRAVELER'S INVENTORY",
                "إدارة الأدوات والموارد", "MANAGE ITEMS AND RESOURCES",
                CloseInventory,
                out inventoryContent,
                out inventorySummaryText,
                out inventoryStatusText);
        }

        private void BuildJournalPanel()
        {
            journalPanelRoot = BuildPanel(
                "Quest Journal Canvas Overlay",
                "دفتر الرحلة", "JOURNEY JOURNAL",
                "المهام النشطة والإنجازات", "ACTIVE QUESTS AND COMPLETED JOURNEYS",
                CloseJournal,
                out journalContent,
                out journalSummaryText,
                out _);
        }

        private GameObject BuildPanel(string name, string titleArabic, string titleEnglish,
            string subtitleArabic, string subtitleEnglish, System.Action closeAction,
            out RectTransform contentRoot, out RTLTextMeshPro summaryText,
            out RTLTextMeshPro statusText)
        {
            RectTransform overlay = PremiumCanvasUIFactory.CreateRect(safeArea, name,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image shade = overlay.gameObject.AddComponent<Image>();
            shade.color = new Color(0.003f, 0.008f, 0.02f, 0.88f);
            shade.raycastTarget = true;

            Image panelImage = PremiumCanvasUIFactory.CreatePanel(overlay, name + " Glass Panel",
                new Vector2(0.13f, 0.07f), new Vector2(0.87f, 0.93f),
                Vector2.zero, Vector2.zero,
                new Color(0.035f, 0.055f, 0.105f, 0.99f), true, true);
            RectTransform panel = panelImage.rectTransform;

            PremiumCanvasUIFactory.CreateText(panel, name + " Title",
                titleArabic, titleEnglish,
                new Vector2(0.06f, 0.865f), new Vector2(0.78f, 0.965f),
                Vector2.zero, Vector2.zero, 28f,
                new Color(0.96f, 0.94f, 1f), TextAlignmentOptions.Center,
                FontStyles.Bold);

            PremiumCanvasUIFactory.CreateText(panel, name + " Subtitle",
                subtitleArabic, subtitleEnglish,
                new Vector2(0.08f, 0.805f), new Vector2(0.92f, 0.86f),
                Vector2.zero, Vector2.zero, 15f,
                new Color(0.72f, 0.78f, 0.91f), TextAlignmentOptions.Center);

            PremiumCanvasUIFactory.CreateButton(panel, name + " Close",
                "إغلاق", "CLOSE",
                new Vector2(0.80f, 0.875f), new Vector2(0.96f, 0.96f),
                Vector2.zero, Vector2.zero, closeAction);

            summaryText = PremiumCanvasUIFactory.CreateText(panel, name + " Summary",
                "", "", new Vector2(0.05f, 0.745f), new Vector2(0.95f, 0.80f),
                Vector2.zero, Vector2.zero, 16f,
                new Color(0.85f, 0.88f, 0.96f), TextAlignmentOptions.Center);

            RectTransform viewport = PremiumCanvasUIFactory.CreateRect(panel,
                name + " Scroll Viewport",
                new Vector2(0.045f, 0.15f), new Vector2(0.955f, 0.73f),
                Vector2.zero, Vector2.zero);
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0.015f, 0.025f, 0.05f, 0.25f);
            viewportImage.raycastTarget = true;
            Mask mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            contentRoot = PremiumCanvasUIFactory.CreateRect(viewport,
                name + " Scroll Content",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 1f));

            VerticalLayoutGroup layout = contentRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 12, 12);
            layout.spacing = 9f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentRoot.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = contentRoot;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.scrollSensitivity = 32f;

            statusText = PremiumCanvasUIFactory.CreateText(panel, name + " Status",
                "", "", new Vector2(0.05f, 0.055f), new Vector2(0.95f, 0.13f),
                Vector2.zero, Vector2.zero, 15f,
                new Color(0.9f, 0.83f, 1f), TextAlignmentOptions.Center);

            overlay.gameObject.SetActive(false);
            return overlay.gameObject;
        }

        private void RefreshInventoryRows()
        {
            if (inventoryContent == null) return;
            ClearRows(inventoryContent);

            if (inventoryData == null)
            {
                if (inventorySummaryText != null)
                    inventorySummaryText.text = PremiumCanvasUIFactory.Localized(
                        "الحقيبة غير متاحة", "Inventory unavailable");
                AddMessageRow(inventoryContent,
                    PremiumCanvasUIFactory.Localized("تعذر تحميل بيانات الحقيبة.",
                        "Inventory data could not be loaded."));
                return;
            }

            if (inventorySummaryText != null)
                inventorySummaryText.text = PremiumCanvasUIFactory.Localized("العملات", "CURRENCY") +
                    "  " + inventoryData.Currency + "     •     " +
                    PremiumCanvasUIFactory.Localized("الخانات", "SLOTS") + "  " +
                    inventoryData.Items.Count + " / " + inventoryData.MaximumSlots;

            if (inventoryStatusText != null && inventoryOverlay != null)
                inventoryStatusText.text = inventoryOverlay.StatusMessage;

            int displayed = 0;
            for (int index = 0; index < inventoryData.Items.Count; index++)
            {
                InventoryStack stack = inventoryData.Items[index];
                if (stack == null || stack.Quantity <= 0) continue;

                InventoryItemDefinition definition = inventoryData.GetItemDefinition(stack.ItemId);
                string displayName = definition != null ? definition.DisplayName : stack.ItemId;
                bool consumable = definition != null &&
                    definition.Kind == InventoryItemKind.Consumable;
                RectTransform row = CreateRow(inventoryContent,
                    "Inventory Item " + index, 92f,
                    new Color(0.08f, 0.12f, 0.20f, 0.92f));

                float textMin = consumable ? 0.30f : 0.06f;
                PremiumCanvasUIFactory.CreateText(row, "Inventory Item Name",
                    displayName, displayName,
                    new Vector2(textMin, 0.48f), new Vector2(0.95f, 0.94f),
                    Vector2.zero, Vector2.zero, 19f,
                    Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                string quantity = PremiumCanvasUIFactory.Localized("الكمية", "QUANTITY") +
                    "  " + stack.Quantity;
                PremiumCanvasUIFactory.CreateText(row, "Inventory Item Quantity",
                    quantity, quantity,
                    new Vector2(textMin, 0.08f), new Vector2(0.95f, 0.46f),
                    Vector2.zero, Vector2.zero, 15f,
                    new Color(0.75f, 0.81f, 0.91f), TextAlignmentOptions.Center);

                if (consumable)
                {
                    Vector2 buttonMin = GameLocale.IsRightToLeft
                        ? new Vector2(0.04f, 0.20f) : new Vector2(0.72f, 0.20f);
                    Vector2 buttonMax = GameLocale.IsRightToLeft
                        ? new Vector2(0.28f, 0.80f) : new Vector2(0.96f, 0.80f);
                    Button useButton = PremiumCanvasUIFactory.CreateButton(row,
                        "Use " + stack.ItemId,
                        "استخدم", "USE",
                        buttonMin, buttonMax,
                        Vector2.zero, Vector2.zero,
                        () => UseItem(stack.ItemId), true);
                    useButton.interactable = inventoryOverlay != null;
                }

                displayed++;
            }

            if (displayed == 0)
                AddMessageRow(inventoryContent,
                    PremiumCanvasUIFactory.Localized(
                        "الحقيبة فارغة. اجمع الموارد من العالم.", 
                        "Your bag is empty. Gather resources in the world."));
        }

        private void RefreshJournalRows()
        {
            if (journalContent == null) return;
            ClearRows(journalContent);

            if (journalSummaryText != null)
            {
                int activeCount = questLog != null ? questLog.ActiveQuests.Count : 0;
                int completedCount = questLog != null ? questLog.CompletedQuestIds.Count : 0;
                journalSummaryText.text = PremiumCanvasUIFactory.Localized("نشطة", "ACTIVE") +
                    "  " + activeCount + "     •     " +
                    PremiumCanvasUIFactory.Localized("مكتملة", "COMPLETED") +
                    "  " + completedCount;
            }

            string[] entries = questLog != null
                ? questLog.GetJournalLines()
                : System.Array.Empty<string>();
            int displayed = 0;
            for (int index = 0; index < entries.Length; index++)
            {
                string line = entries[index];
                if (string.IsNullOrWhiteSpace(line)) continue;

                bool detail = line.StartsWith("• ") || line.StartsWith("✓ ");
                RectTransform row = CreateRow(journalContent,
                    "Quest Entry " + index, detail ? 66f : 82f,
                    detail
                        ? new Color(0.055f, 0.09f, 0.15f, 0.78f)
                        : new Color(0.10f, 0.13f, 0.22f, 0.96f));

                PremiumCanvasUIFactory.CreateText(row, "Quest Entry Text",
                    line, line,
                    new Vector2(0.055f, 0.05f), new Vector2(0.945f, 0.95f),
                    Vector2.zero, Vector2.zero, detail ? 16f : 19f,
                    detail ? new Color(0.83f, 0.87f, 0.95f) : Color.white,
                    TextAlignmentOptions.Center,
                    detail ? FontStyles.Normal : FontStyles.Bold);
                displayed++;
            }

            if (displayed == 0)
                AddMessageRow(journalContent,
                    PremiumCanvasUIFactory.Localized(
                        "لا توجد مهام بعد. تحدث مع شخصيات العالم لقبول المهام.",
                        "No quests yet. Speak to the people of the world to accept quests."));
        }

        private void UseItem(string itemId)
        {
            if (inventoryOverlay == null) return;
            inventoryOverlay.UseItemFromUI(itemId);
            RefreshInventoryRows();
        }

        private void CloseInventory()
        {
            inventoryOverlay?.CloseInventory();
            if (inventoryPanelRoot != null) inventoryPanelRoot.SetActive(false);
        }

        private void CloseJournal()
        {
            journalOverlay?.CloseJournal();
            if (journalPanelRoot != null) journalPanelRoot.SetActive(false);
        }

        private static RectTransform CreateRow(Transform parent, string name,
            float preferredHeight, Color color)
        {
            GameObject rowObject = new GameObject(name,
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            RectTransform row = rowObject.GetComponent<RectTransform>();
            row.SetParent(parent, false);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(0f, preferredHeight);

            Image image = rowObject.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;

            LayoutElement element = rowObject.GetComponent<LayoutElement>();
            element.minHeight = preferredHeight;
            element.preferredHeight = preferredHeight;
            element.flexibleHeight = 0f;
            return row;
        }

        private static void AddMessageRow(Transform parent, string message)
        {
            RectTransform row = CreateRow(parent, "Empty State Message", 104f,
                new Color(0.06f, 0.10f, 0.17f, 0.82f));
            PremiumCanvasUIFactory.CreateText(row, "Empty State Text",
                message, message,
                new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f),
                Vector2.zero, Vector2.zero, 18f,
                new Color(0.87f, 0.90f, 0.96f), TextAlignmentOptions.Center);
        }

        private static void ClearRows(Transform content)
        {
            for (int index = content.childCount - 1; index >= 0; index--)
            {
                GameObject child = content.GetChild(index).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }
    }
}
