using UnityEngine;
using UnityEngine.UI;
using RTLTMPro;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.UI
{
    /// <summary>
    /// Canvas world map backed only by discovered regions and discovered map locations.
    /// The WorldMapController remains the authority for travel validation and scene loading.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PremiumWorldMapCanvasView : MonoBehaviour
    {
        public static bool IsActive { get; private set; }

        [SerializeField] private WorldMapController worldMap;

        private RectTransform safeArea;
        private CanvasGroup canvasGroup;
        private GameObject panelRoot;
        private RectTransform regionContent;
        private RectTransform locationContent;
        private RTLTextMeshPro currentLocationText;
        private RTLTextMeshPro statusText;
        private float refreshAt;

        private void Awake()
        {
            ResolveReferences();
            PremiumCanvasUIFactory.CreateCanvas(transform,
                "EOTR Premium World Map Canvas", 50,
                out safeArea, out canvasGroup);

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }

            BuildInterface();
            RefreshMap();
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

        public void Configure(WorldMapController controller)
        {
            Unsubscribe();
            worldMap = controller;
            Subscribe();
            RefreshMap();
        }

        private void ResolveReferences()
        {
            if (worldMap == null)
                worldMap = FindFirstObjectByType<WorldMapController>();
        }

        private void Subscribe()
        {
            if (worldMap == null || worldMap.Discovery == null) return;
            worldMap.Discovery.RegionDiscovered += HandleDiscoveryChanged;
            worldMap.Discovery.LocationDiscovered += HandleDiscoveryChanged;
        }

        private void Unsubscribe()
        {
            if (worldMap == null || worldMap.Discovery == null) return;
            worldMap.Discovery.RegionDiscovered -= HandleDiscoveryChanged;
            worldMap.Discovery.LocationDiscovered -= HandleDiscoveryChanged;
        }

        private void HandleDiscoveryChanged(string ignored)
        {
            RefreshMap();
        }

        private void Update()
        {
            if (safeArea != null)
                PremiumCanvasUIFactory.ApplySafeArea(safeArea);

            bool open = worldMap != null && worldMap.IsOpen;
            if (panelRoot != null && panelRoot.activeSelf != open)
            {
                panelRoot.SetActive(open);
                if (open) RefreshMap();
            }

            if (open && Time.unscaledTime >= refreshAt)
            {
                refreshAt = Time.unscaledTime + 0.35f;
                RefreshHeader();
            }
        }

        private void BuildInterface()
        {
            RectTransform overlay = PremiumCanvasUIFactory.CreateRect(safeArea,
                "Aetheria World Map Overlay",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image shade = overlay.gameObject.AddComponent<Image>();
            shade.color = new Color(0.003f, 0.008f, 0.02f, 0.90f);
            shade.raycastTarget = true;

            Image panelImage = PremiumCanvasUIFactory.CreatePanel(overlay,
                "Aetheria World Map Glass Panel",
                new Vector2(0.07f, 0.07f), new Vector2(0.93f, 0.93f),
                Vector2.zero, Vector2.zero,
                new Color(0.035f, 0.055f, 0.105f, 0.99f), true, true);
            RectTransform panel = panelImage.rectTransform;

            PremiumCanvasUIFactory.CreateText(panel, "World Map Title",
                "خريطة أثيريا", "AETHERIA WORLD MAP",
                new Vector2(0.06f, 0.875f), new Vector2(0.76f, 0.97f),
                Vector2.zero, Vector2.zero, 30f,
                new Color(0.96f, 0.94f, 1f), TextAlignmentOptions.Center,
                FontStyles.Bold);

            PremiumCanvasUIFactory.CreateButton(panel, "World Map Close",
                "إغلاق", "CLOSE",
                new Vector2(0.82f, 0.885f), new Vector2(0.96f, 0.965f),
                Vector2.zero, Vector2.zero, CloseMap);

            currentLocationText = PremiumCanvasUIFactory.CreateText(panel,
                "World Map Current Location",
                "موقعك الحالي", "CURRENT LOCATION",
                new Vector2(0.05f, 0.81f), new Vector2(0.95f, 0.865f),
                Vector2.zero, Vector2.zero, 17f,
                new Color(0.82f, 0.86f, 0.96f), TextAlignmentOptions.Center);

            PremiumCanvasUIFactory.CreateText(panel, "World Map Region Heading",
                "المناطق الخمس", "THE FIVE REGIONS",
                new Vector2(0.045f, 0.745f), new Vector2(0.355f, 0.80f),
                Vector2.zero, Vector2.zero, 19f,
                new Color(0.82f, 0.70f, 1f), TextAlignmentOptions.Center,
                FontStyles.Bold);

            PremiumCanvasUIFactory.CreateText(panel, "World Map Discovery Heading",
                "المعالم المكتشفة", "DISCOVERED SITES",
                new Vector2(0.385f, 0.745f), new Vector2(0.955f, 0.80f),
                Vector2.zero, Vector2.zero, 19f,
                new Color(0.82f, 0.70f, 1f), TextAlignmentOptions.Center,
                FontStyles.Bold);

            regionContent = CreateScrollContent(panel, "Discovered Regions Scroll",
                new Vector2(0.035f, 0.13f), new Vector2(0.365f, 0.735f));
            locationContent = CreateScrollContent(panel, "Discovered Sites Scroll",
                new Vector2(0.385f, 0.13f), new Vector2(0.965f, 0.735f));

            statusText = PremiumCanvasUIFactory.CreateText(panel, "World Map Status",
                "", "", new Vector2(0.05f, 0.045f), new Vector2(0.95f, 0.115f),
                Vector2.zero, Vector2.zero, 15f,
                new Color(0.86f, 0.83f, 0.98f), TextAlignmentOptions.Center);

            panelRoot = overlay.gameObject;
            panelRoot.SetActive(false);
        }

        private RectTransform CreateScrollContent(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax)
        {
            RectTransform viewport = PremiumCanvasUIFactory.CreateRect(parent, name,
                anchorMin, anchorMax, Vector2.zero, Vector2.zero);
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0.012f, 0.022f, 0.045f, 0.22f);
            viewportImage.raycastTarget = true;
            Mask mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            RectTransform content = PremiumCanvasUIFactory.CreateRect(viewport,
                name + " Content",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 1f));

            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 10, 10);
            layout.spacing = 9f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.scrollSensitivity = 34f;
            return content;
        }

        private void RefreshMap()
        {
            if (regionContent == null || locationContent == null) return;
            ClearRows(regionContent);
            ClearRows(locationContent);
            RefreshHeader();
            RefreshRegionRows();
            RefreshLocationRows();
        }

        private void RefreshHeader()
        {
            if (currentLocationText == null) return;
            string currentId = worldMap != null ? worldMap.CurrentRegionId : string.Empty;
            WorldRegionDefinition current = FindRegion(currentId);
            string name = current != null ? current.DisplayName :
                PremiumCanvasUIFactory.Localized("غير معروف", "Unknown");
            currentLocationText.text = PremiumCanvasUIFactory.Localized(
                "موقعك الحالي: ", "CURRENT REGION: ") + name;
        }

        private void RefreshRegionRows()
        {
            if (worldMap == null) return;
            WorldRegionDefinition[] regions = worldMap.Regions;
            int displayed = 0;

            for (int index = 0; index < regions.Length; index++)
            {
                WorldRegionDefinition region = regions[index];
                if (region == null) continue;

                bool discovered = worldMap.Discovery != null &&
                    worldMap.Discovery.IsDiscovered(region.RegionId);
                bool lockedByLevel = worldMap.CurrentLevel < region.UnlockLevel;
                string state = discovered
                    ? PremiumCanvasUIFactory.Localized("مكتشفة", "DISCOVERED")
                    : lockedByLevel
                        ? PremiumCanvasUIFactory.Localized("مقفلة", "LOCKED")
                        : PremiumCanvasUIFactory.Localized("غير مكتشفة", "UNDISCOVERED");
                string label = (region.RegionId == worldMap.CurrentRegionId ? "◆ " : "◇ ") +
                    region.DisplayName + "  •  " + state;

                RectTransform row = CreateRow(regionContent,
                    "Region " + region.RegionId, 88f,
                    new Color(0.075f, 0.105f, 0.18f, 0.95f));
                Button select = PremiumCanvasUIFactory.CreateButton(row,
                    "Select Region " + region.RegionId,
                    label, label,
                    new Vector2(0.025f, 0.06f), new Vector2(0.975f, 0.94f),
                    Vector2.zero, Vector2.zero,
                    () => SelectRegion(region.RegionId));
                select.interactable = discovered;
                displayed++;
            }

            if (displayed == 0)
                AddMessage(regionContent,
                    PremiumCanvasUIFactory.Localized("لا توجد مناطق متاحة بعد.",
                        "No regions are available yet."));
        }

        private void RefreshLocationRows()
        {
            if (worldMap == null || worldMap.Discovery == null)
            {
                AddMessage(locationContent,
                    PremiumCanvasUIFactory.Localized("بيانات الاستكشاف غير متاحة.",
                        "Discovery data is unavailable."));
                return;
            }

            WorldRegionDefinition selected = FindRegion(worldMap.SelectedRegionId);
            if (selected == null || !worldMap.Discovery.IsDiscovered(selected.RegionId))
            {
                AddMessage(locationContent,
                    PremiumCanvasUIFactory.Localized(
                        "اختر منطقة مكتشفة لعرض معالمها.",
                        "Select a discovered region to reveal its sites."));
                return;
            }

            WorldMapLocationDefinition[] locations = worldMap.Locations;
            int shown = 0;
            for (int index = 0; index < locations.Length; index++)
            {
                WorldMapLocationDefinition location = locations[index];
                if (location == null || location.RegionId != selected.RegionId ||
                    !worldMap.Discovery.IsLocationDiscovered(location.LocationId))
                    continue;

                RectTransform row = CreateRow(locationContent,
                    "Location " + location.LocationId, 92f,
                    new Color(0.065f, 0.095f, 0.16f, 0.94f));

                string type = KindLabel(location.Kind);
                float textMax = location.IsFastTravelPoint ? 0.71f : 0.96f;
                PremiumCanvasUIFactory.CreateText(row, "Location Name",
                    type + "  •  " + location.DisplayName,
                    type + "  •  " + location.DisplayName,
                    new Vector2(0.035f, 0.08f), new Vector2(textMax, 0.92f),
                    Vector2.zero, Vector2.zero, 18f,
                    Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

                if (location.IsFastTravelPoint)
                {
                    Vector2 buttonMin = GameLocale.IsRightToLeft
                        ? new Vector2(0.72f, 0.18f) : new Vector2(0.72f, 0.18f);
                    Button travel = PremiumCanvasUIFactory.CreateButton(row,
                        "Fast Travel " + location.LocationId,
                        "سفر سريع", "FAST TRAVEL",
                        buttonMin, new Vector2(0.97f, 0.82f),
                        Vector2.zero, Vector2.zero,
                        () => TryFastTravel(location.LocationId), true);
                    travel.interactable = !worldMap.IsLoading;
                }

                shown++;
            }

            if (shown == 0)
                AddMessage(locationContent,
                    PremiumCanvasUIFactory.Localized(
                        "لا توجد مواقع مكتشفة هنا بعد. استكشف المزارات والمعالم.",
                        "No discovered sites yet. Explore to reveal shrines and landmarks."));
        }

        private void SelectRegion(string regionId)
        {
            if (worldMap == null) return;
            worldMap.OpenMapForRegion(regionId);
            if (statusText != null)
                statusText.text = PremiumCanvasUIFactory.Localized(
                    "تم تحديد المنطقة.", "Region selected.");
            RefreshMap();
        }

        private void TryFastTravel(string locationId)
        {
            if (worldMap == null) return;
            bool started = worldMap.TryFastTravel(locationId);
            if (!started)
            {
                if (statusText != null)
                    statusText.text = PremiumCanvasUIFactory.Localized(
                        "تعذر بدء السفر السريع. تحقق من اكتشاف المزار وحالة التحميل.",
                        "Fast travel could not start. Check shrine discovery and loading state.");
                return;
            }

            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void CloseMap()
        {
            worldMap?.CloseMap();
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private WorldRegionDefinition FindRegion(string id)
        {
            if (worldMap == null || string.IsNullOrWhiteSpace(id)) return null;
            WorldRegionDefinition[] regions = worldMap.Regions;
            for (int index = 0; index < regions.Length; index++)
                if (regions[index] != null && regions[index].RegionId == id)
                    return regions[index];
            return null;
        }

        private static string KindLabel(MapLocationKind kind)
        {
            switch (kind)
            {
                case MapLocationKind.Shrine: return GameLocale.Text("مزار", "SHRINE");
                case MapLocationKind.Quest: return GameLocale.Text("مهمة", "QUEST");
                case MapLocationKind.Boss: return GameLocale.Text("زعيم", "BOSS");
                case MapLocationKind.LockedArea: return GameLocale.Text("منطقة مقفلة", "LOCKED AREA");
                case MapLocationKind.Cave: return GameLocale.Text("كهف", "CAVE");
                case MapLocationKind.Dungeon: return GameLocale.Text("دهليز", "DUNGEON");
                case MapLocationKind.Secret: return GameLocale.Text("سر", "SECRET");
                case MapLocationKind.Village: return GameLocale.Text("قرية", "VILLAGE");
                default: return GameLocale.Text("معلم", "LANDMARK");
            }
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

        private static void AddMessage(Transform parent, string message)
        {
            RectTransform row = CreateRow(parent, "Map Empty State", 110f,
                new Color(0.06f, 0.10f, 0.17f, 0.82f));
            PremiumCanvasUIFactory.CreateText(row, "Map Empty State Text",
                message, message,
                new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.92f),
                Vector2.zero, Vector2.zero, 17f,
                new Color(0.87f, 0.90f, 0.96f), TextAlignmentOptions.Center);
        }

        private static void ClearRows(Transform content)
        {
            for (int index = content.childCount - 1; index >= 0; index--)
            {
                GameObject child = content.GetChild(index).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }
    }
}
