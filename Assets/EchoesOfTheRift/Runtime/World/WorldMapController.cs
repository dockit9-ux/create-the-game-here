using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.UI;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class WorldMapController : MonoBehaviour
    {
        [SerializeField] private WorldDiscoveryState discoveryState;
        [SerializeField] private WorldRegionLoader regionLoader;
        [SerializeField] private PlayerSaveController saveController;
        [SerializeField] private PlayerProgression progression;
        [SerializeField] private WorldRegionDefinition[] regions;
        [SerializeField] private WorldMapLocationDefinition[] locations;

        private bool isOpen;
        private string selectedRegionId;
        private Vector2 scrollPosition;
        private GUIStyle headerStyle;
        private GUIStyle bodyStyle;

        public bool IsOpen => isOpen;
        public string SelectedRegionId => selectedRegionId;
        public WorldDiscoveryState Discovery => discoveryState;
        public WorldRegionDefinition[] Regions => regions ?? System.Array.Empty<WorldRegionDefinition>();
        public WorldMapLocationDefinition[] Locations => locations ?? System.Array.Empty<WorldMapLocationDefinition>();
        public string CurrentRegionId => saveController != null ? saveController.CurrentRegion : selectedRegionId;
        public int CurrentLevel => progression != null ? progression.Level : 1;
        public bool IsLoading => regionLoader != null && regionLoader.IsLoading;

        private void Awake()
        {
            if (discoveryState == null) discoveryState = GetComponent<WorldDiscoveryState>();
            if (regionLoader == null) regionLoader = GetComponent<WorldRegionLoader>();
            if (saveController == null) saveController = GetComponent<PlayerSaveController>();
            if (progression == null) progression = GetComponent<PlayerProgression>();
        }

        public void Configure(WorldDiscoveryState discovery, WorldRegionLoader loader,
            PlayerSaveController save, PlayerProgression playerProgression,
            WorldRegionDefinition[] knownRegions, WorldMapLocationDefinition[] knownLocations)
        {
            discoveryState = discovery;
            regionLoader = loader;
            saveController = save;
            progression = playerProgression;
            regions = knownRegions;
            locations = knownLocations;
            if (string.IsNullOrEmpty(selectedRegionId) && save != null)
                selectedRegionId = save.CurrentRegion;
        }

        public void OpenMap()
        {
            if (string.IsNullOrEmpty(selectedRegionId) && saveController != null)
                selectedRegionId = saveController.CurrentRegion;
            isOpen = true;
        }

        public void OpenMapForRegion(string regionId)
        {
            if (FindRegion(regionId) != null &&
                (discoveryState == null || discoveryState.IsDiscovered(regionId)))
                selectedRegionId = regionId;
            OpenMap();
        }

        public void CloseMap() { isOpen = false; }

        public bool TryFastTravel(string locationId)
        {
            WorldMapLocationDefinition location = FindLocation(locationId);
            if (location == null || !location.IsFastTravelPoint ||
                discoveryState == null || !discoveryState.IsLocationDiscovered(locationId) ||
                regionLoader == null)
                return false;

            WorldRegionDefinition region = FindRegion(location.RegionId);
            if (region == null) return false;
            bool started = regionLoader.LoadRegionAt(
                region, location.FastTravelPosition, location.FastTravelRotation);
            if (started)
            {
                selectedRegionId = location.RegionId;
                isOpen = false;
            }
            return started;
        }

        private void OnGUI()
        {
            if (PremiumWorldMapCanvasView.IsActive) return;
            EnsureStyles();
            GameLocale.ApplyTextAlignment(headerStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            GameLocale.ApplyTextAlignment(bodyStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            Rect safe = Screen.safeArea;
            float guiTop = Screen.height - safe.yMax;
            float mapButtonX = GameLocale.IsRightToLeft ? safe.x + 12f : Mathf.Max(safe.x + 12f, safe.xMax - 270f);
            Rect mapButton = new Rect(mapButtonX, guiTop + 12f, 120f, 40f);
            string toggleLabel = GameLocale.Text("الخريطة", "World Map");
            if (GUI.Button(mapButton, GameLocale.ForDisplay(toggleLabel))) isOpen = !isOpen;
            if (!isOpen) return;

            float screenWidth = Screen.width;
            float panelWidth = Mathf.Min(560f, screenWidth - 20f);
            float panelHeight = Mathf.Min(620f, Screen.height - 24f);
            Rect panel = new Rect((screenWidth - panelWidth) * 0.5f, 12f, panelWidth, panelHeight);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? panel.x + 104f : panel.x + 16f, panel.y + 8f, panel.width - 120f, 30f),
                GameLocale.ForDisplay(GameLocale.Text("خريطة أثيريا", "Aetheria World Map")), headerStyle);
            if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? panel.x + 14f : panel.xMax - 58f, panel.y + 8f, 44f, 30f),
                GameLocale.ForDisplay(GameLocale.Text("إغلاق", "Close"))))
            {
                isOpen = false;
                return;
            }

            float viewTop = panel.y + 44f;
            float viewHeight = panel.height - 56f;
            Rect view = new Rect(panel.x + 10f, viewTop, panel.width - 20f, viewHeight);
            Rect content = new Rect(0f, 0f, panel.width - 48f, 650f);
            scrollPosition = GUI.BeginScrollView(view, scrollPosition, content);
            float y = 6f;

            string currentRegion = saveController != null ? saveController.CurrentRegion : selectedRegionId;
            string currentName = FindRegion(currentRegion) != null
                ? FindRegion(currentRegion).DisplayName
                : GameLocale.Text("غير معروف", "Unknown");
            GUI.Label(new Rect(8f, y, content.width - 16f, 30f),
                GameLocale.ForDisplay(GameLocale.Text("موقعك الحالي: ", "Current location: ") + currentName),
                bodyStyle);
            y += 34f;

            GUI.Label(new Rect(8f, y, content.width - 16f, 26f),
                GameLocale.ForDisplay(GameLocale.Text("المناطق الخمس", "Five regions")), headerStyle);
            y += 30f;

            if (regions != null)
            {
                for (int index = 0; index < regions.Length; index++)
                {
                    WorldRegionDefinition region = regions[index];
                    if (region == null) continue;
                    bool discovered = discoveryState != null && discoveryState.IsDiscovered(region.RegionId);
                    int level = progression != null ? progression.Level : 1;
                    bool locked = level < region.UnlockLevel;
                    string stateLabel = discovered
                        ? GameLocale.Text("مكتشفة", "Discovered")
                        : locked
                            ? GameLocale.Text("مقفلة • مستوى ", "Locked • Level ") + region.UnlockLevel
                            : GameLocale.Text("غير مكتشفة", "Undiscovered");
                    string prefix = region.RegionId == currentRegion ? "◆ " : "◇ ";
                    GUI.enabled = discovered;
                    if (GUI.Button(new Rect(8f, y, content.width - 16f, 28f),
                        GameLocale.ForDisplay(prefix + region.DisplayName + "  —  " + stateLabel)))
                        selectedRegionId = region.RegionId;
                    GUI.enabled = true;
                    y += 32f;
                }
            }

            WorldRegionDefinition selected = FindRegion(selectedRegionId);
            GUI.Label(new Rect(8f, y, content.width - 16f, 28f),
                GameLocale.ForDisplay(selected != null ? GameLocale.Text("المواقع المكتشفة في: ", "Discovered sites in: ") + selected.DisplayName
                    : GameLocale.Text("اكتشف منطقة لعرض مواقعها", "Discover a region to reveal its sites")),
                headerStyle);
            y += 30f;

            int shown = 0;
            if (selected != null && locations != null && discoveryState != null)
            {
                for (int index = 0; index < locations.Length; index++)
                {
                    WorldMapLocationDefinition location = locations[index];
                    if (location == null || location.RegionId != selected.RegionId ||
                        !discoveryState.IsLocationDiscovered(location.LocationId))
                        continue;

                    string typeLabel = KindLabel(location.Kind);
                    GUI.Label(new Rect(GameLocale.IsRightToLeft ? 150f : 8f, y, content.width - 170f, 28f),
                        GameLocale.ForDisplay(typeLabel + " • " + location.DisplayName), bodyStyle);
                    if (location.IsFastTravelPoint)
                    {
                        GUI.enabled = regionLoader != null && !regionLoader.IsLoading;
                        if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? 8f : content.width - 150f, y, 140f, 28f),
                            GameLocale.ForDisplay(GameLocale.Text("سفر سريع", "Fast Travel"))))
                            TryFastTravel(location.LocationId);
                        GUI.enabled = true;
                    }
                    y += 32f;
                    shown++;
                }
            }

            if (shown == 0)
            {
                GUI.Label(new Rect(8f, y, content.width - 16f, 42f),
                    GameLocale.ForDisplay(GameLocale.Text("لا توجد مواقع مكتشفة هنا بعد. ابحث عن المزارات والمعالم.", 
                        "No discovered locations here yet. Explore to reveal shrines and landmarks.")),
                    bodyStyle);
                y += 44f;
            }

            y += 18f;
            GUI.EndScrollView();
        }

        private void EnsureStyles()
        {
            if (headerStyle != null) return;
            headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 42, 13, 21),
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 52, 11, 17),
                wordWrap = true
            };
        }

        private string KindLabel(MapLocationKind kind)
        {
            switch (kind)
            {
                case MapLocationKind.Shrine: return GameLocale.Text("مزار", "Shrine");
                case MapLocationKind.Quest: return GameLocale.Text("مهمة", "Quest");
                case MapLocationKind.Boss: return GameLocale.Text("زعيم", "Boss");
                case MapLocationKind.LockedArea: return GameLocale.Text("منطقة مقفلة", "Locked area");
                case MapLocationKind.Cave: return GameLocale.Text("كهف", "Cave");
                case MapLocationKind.Dungeon: return GameLocale.Text("دَهْلِيز", "Dungeon");
                case MapLocationKind.Secret: return GameLocale.Text("سرّ", "Secret");
                case MapLocationKind.Village: return GameLocale.Text("قرية", "Village");
                default: return GameLocale.Text("مَعْلَم", "Landmark");
            }
        }

        private WorldRegionDefinition FindRegion(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || regions == null) return null;
            for (int index = 0; index < regions.Length; index++)
                if (regions[index] != null && regions[index].RegionId == id)
                    return regions[index];
            return null;
        }

        private WorldMapLocationDefinition FindLocation(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || locations == null) return null;
            for (int index = 0; index < locations.Length; index++)
                if (locations[index] != null && locations[index].LocationId == id)
                    return locations[index];
            return null;
        }
    }
}