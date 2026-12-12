using UnityEngine;
using UnityEngine.UI;
using TMPro;
using RTLTMPro;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.Settings;

namespace EchoesOfTheRift.UI
{
    [DisallowMultipleComponent]
    public sealed class PremiumMainMenuCanvasView : MonoBehaviour
    {
        public static bool IsActive { get; private set; }

        [SerializeField] private MainMenuController menu;
        [SerializeField] private GameSettingsController settings;

        private CanvasGroup canvasGroup;
        private RectTransform safeArea;
        private RectTransform menuPanel;
        private GameObject overwritePanel;
        private GameObject creditsPanel;
        private GameObject settingsPanel;
        private RectTransform overwriteContent;
        private RectTransform creditsContent;
        private RectTransform settingsContent;
        private Button continueButton;
        private Button[] slotButtons = new Button[SaveService.SaveSlotCount];
        private RTLTextMeshPro statusText;
        private RTLTextMeshPro titleText;
        private RTLTextMeshPro subtitleText;
        private RTLTextMeshPro newGameText;
        private RTLTextMeshPro continueText;
        private RTLTextMeshPro languageText;
        private float introTime;
        private float refreshAt;
        private bool previousRightToLeft;

        private void OnEnable()
        {
            IsActive = true;
        }

        private void OnDisable()
        {
            IsActive = false;
        }

        private void Awake()
        {
            if (menu == null) menu = GetComponent<MainMenuController>();
            if (settings == null) settings = GetComponent<GameSettingsController>();
            BuildInterface();
        }

        private void Start()
        {
            introTime = Time.unscaledTime;
            RefreshInterface(true);
        }

        private void Update()
        {
            if (safeArea != null) PremiumCanvasUIFactory.ApplySafeArea(safeArea);

            if (canvasGroup != null && canvasGroup.alpha < 1f)
            {
                float normalized = Mathf.Clamp01((Time.unscaledTime - introTime) / 0.75f);
                canvasGroup.alpha = Mathf.SmoothStep(0f, 1f, normalized);
                canvasGroup.interactable = normalized >= 0.78f;
            }

            if (Time.unscaledTime >= refreshAt)
            {
                refreshAt = Time.unscaledTime + 0.15f;
                RefreshInterface(false);
            }
        }

        public void Configure(MainMenuController controller, GameSettingsController gameSettings)
        {
            menu = controller;
            settings = gameSettings;
        }

        private void BuildInterface()
        {
            PremiumCanvasUIFactory.CreateCanvas(transform, "EOTR Premium Main Menu Canvas", 40,
                out safeArea, out canvasGroup);

            PremiumCanvasUIFactory.CreatePanel(safeArea, "Atmosphere Tint",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.012f, 0.022f, 0.052f, 0.48f));

            menuPanel = PremiumCanvasUIFactory.CreateRect(safeArea, "Main Menu Glass Panel",
                new Vector2(0.035f, 0.055f), new Vector2(0.465f, 0.945f),
                Vector2.zero, Vector2.zero);
            Image glass = menuPanel.gameObject.AddComponent<Image>();
            glass.sprite = GetPanelSprite();
            glass.type = Image.Type.Sliced;
            glass.color = new Color(0.025f, 0.045f, 0.085f, 0.92f);
            glass.raycastTarget = true;
            Outline edge = menuPanel.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0.63f, 0.47f, 0.88f, 0.42f);
            edge.effectDistance = new Vector2(2f, -2f);

            PremiumCanvasUIFactory.CreatePanel(menuPanel, "Violet Accent",
                new Vector2(0.04f, 0.945f), new Vector2(0.96f, 0.952f),
                Vector2.zero, Vector2.zero, new Color(0.64f, 0.43f, 0.94f, 0.9f));

            titleText = PremiumCanvasUIFactory.CreateText(menuPanel, "Game Title",
                "أصداء الصدع", "ECHOES OF THE RIFT",
                new Vector2(0.08f, 0.79f), new Vector2(0.92f, 0.94f),
                Vector2.zero, Vector2.zero, 48f,
                new Color(0.94f, 0.94f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);

            subtitleText = PremiumCanvasUIFactory.CreateText(menuPanel, "Game Tagline",
                "حين يستيقظ الصدع، يتردد صدى العالم.",
                "WHEN THE RIFT AWAKENS, THE WORLD ANSWERS.",
                new Vector2(0.08f, 0.735f), new Vector2(0.92f, 0.81f),
                Vector2.zero, Vector2.zero, 18f,
                new Color(0.72f, 0.79f, 0.91f), TextAlignmentOptions.Center);

            PremiumCanvasUIFactory.CreateText(menuPanel, "Save Slot Header",
                "اختر خانة الرحلة", "SELECT YOUR JOURNEY",
                new Vector2(0.08f, 0.665f), new Vector2(0.92f, 0.715f),
                Vector2.zero, Vector2.zero, 18f,
                new Color(0.8f, 0.73f, 0.96f), TextAlignmentOptions.Center, FontStyles.Bold);

            for (int slot = 1; slot <= SaveService.SaveSlotCount; slot++)
            {
                int capturedSlot = slot;
                float xMin = 0.08f + (slot - 1) * 0.285f;
                float xMax = xMin + 0.265f;
                slotButtons[slot - 1] = PremiumCanvasUIFactory.CreateButton(menuPanel,
                    "Save Slot " + slot,
                    "الخانة " + slot, "SLOT " + slot,
                    new Vector2(xMin, 0.585f), new Vector2(xMax, 0.655f),
                    Vector2.zero, Vector2.zero,
                    () => menu?.UiSelectSaveSlot(capturedSlot));
            }

            Button newGame = PremiumCanvasUIFactory.CreateButton(menuPanel, "New Game Action",
                "بدء رحلة جديدة", "BEGIN NEW JOURNEY",
                new Vector2(0.08f, 0.485f), new Vector2(0.92f, 0.565f),
                Vector2.zero, Vector2.zero, RequestNewGame, true);
            newGameText = newGame.GetComponentInChildren<RTLTextMeshPro>(true);

            continueButton = PremiumCanvasUIFactory.CreateButton(menuPanel, "Continue Action",
                "متابعة الرحلة", "CONTINUE JOURNEY",
                new Vector2(0.08f, 0.385f), new Vector2(0.92f, 0.465f),
                Vector2.zero, Vector2.zero, () => menu?.UiRequestContinue());
            continueText = continueButton.GetComponentInChildren<RTLTextMeshPro>(true);

            PremiumCanvasUIFactory.CreateButton(menuPanel, "Settings Action",
                "الإعدادات", "SETTINGS",
                new Vector2(0.08f, 0.285f), new Vector2(0.485f, 0.36f),
                Vector2.zero, Vector2.zero, () => SetPanelVisible(settingsPanel, true));
            PremiumCanvasUIFactory.CreateButton(menuPanel, "Credits Action",
                "عن اللعبة", "ABOUT",
                new Vector2(0.515f, 0.285f), new Vector2(0.92f, 0.36f),
                Vector2.zero, Vector2.zero, () =>
                {
                    menu?.UiSetCreditsOpen(true);
                    SetPanelVisible(creditsPanel, true);
                });

            statusText = PremiumCanvasUIFactory.CreateText(menuPanel, "Menu Status",
                "", "", new Vector2(0.08f, 0.19f), new Vector2(0.92f, 0.27f),
                Vector2.zero, Vector2.zero, 15f,
                new Color(1f, 0.77f, 0.55f), TextAlignmentOptions.Center);

            Button language = PremiumCanvasUIFactory.CreateButton(menuPanel, "Language Action",
                "English", "العربية", new Vector2(0.08f, 0.075f), new Vector2(0.48f, 0.145f),
                Vector2.zero, Vector2.zero, ToggleLanguage);
            languageText = language.GetComponentInChildren<RTLTextMeshPro>(true);

            PremiumCanvasUIFactory.CreateButton(menuPanel, "Exit Action",
                "خروج", "EXIT", new Vector2(0.515f, 0.075f), new Vector2(0.92f, 0.145f),
                Vector2.zero, Vector2.zero, Application.Quit);

            BuildOverwritePanel();
            BuildCreditsPanel();
            BuildSettingsPanel();
        }

        private void BuildOverwritePanel()
        {
            overwritePanel = BuildModal("Overwrite Confirmation", out overwriteContent);
            Transform panel = overwriteContent;
            PremiumCanvasUIFactory.CreateText(panel, "Overwrite Title",
                "تأكيد استبدال الحفظ", "OVERWRITE SAVE",
                new Vector2(0.08f, 0.68f), new Vector2(0.92f, 0.9f),
                Vector2.zero, Vector2.zero, 29f, Color.white,
                TextAlignmentOptions.Center, FontStyles.Bold);
            PremiumCanvasUIFactory.CreateText(panel, "Overwrite Warning",
                "هذه الخانة تحتوي تقدماً محفوظاً. بدء رحلة جديدة سيمسح هذا التقدم.",
                "This slot contains saved progress. Starting a new journey will erase it.",
                new Vector2(0.1f, 0.37f), new Vector2(0.9f, 0.69f),
                Vector2.zero, Vector2.zero, 20f,
                new Color(0.82f, 0.86f, 0.95f), TextAlignmentOptions.Center);
            PremiumCanvasUIFactory.CreateButton(panel, "Confirm Erase",
                "مسح وبدء جديد", "ERASE & START",
                new Vector2(0.08f, 0.12f), new Vector2(0.48f, 0.29f),
                Vector2.zero, Vector2.zero, () =>
                {
                    menu?.UiConfirmOverwrite();
                    SetPanelVisible(overwritePanel, false);
                }, true);
            PremiumCanvasUIFactory.CreateButton(panel, "Cancel Erase",
                "إلغاء", "CANCEL",
                new Vector2(0.52f, 0.12f), new Vector2(0.92f, 0.29f),
                Vector2.zero, Vector2.zero, () =>
                {
                    menu?.UiCancelOverwrite();
                    SetPanelVisible(overwritePanel, false);
                });
        }

        private void BuildCreditsPanel()
        {
            creditsPanel = BuildModal("Project Credits", out creditsContent);
            Transform panel = creditsContent;
            PremiumCanvasUIFactory.CreateText(panel, "Credits Title",
                "أصداء الصدع", "ECHOES OF THE RIFT",
                new Vector2(0.08f, 0.72f), new Vector2(0.92f, 0.9f),
                Vector2.zero, Vector2.zero, 32f, Color.white,
                TextAlignmentOptions.Center, FontStyles.Bold);
            PremiumCanvasUIFactory.CreateText(panel, "Credits Description",
                "لعبة تقمّص أدوار وحركة ثلاثية الأبعاد قيد التطوير.\nعالم أصلي، رحلة فردية، ومغامرة تُبنى بعناية.",
                "A 3D action RPG in development.\nAn original world, a single-player journey, and an adventure built with care.",
                new Vector2(0.12f, 0.38f), new Vector2(0.88f, 0.73f),
                Vector2.zero, Vector2.zero, 21f,
                new Color(0.82f, 0.86f, 0.95f), TextAlignmentOptions.Center);
            PremiumCanvasUIFactory.CreateButton(panel, "Credits Close",
                "إغلاق", "CLOSE",
                new Vector2(0.26f, 0.12f), new Vector2(0.74f, 0.27f),
                Vector2.zero, Vector2.zero, () =>
                {
                    menu?.UiSetCreditsOpen(false);
                    SetPanelVisible(creditsPanel, false);
                });
        }

        private void BuildSettingsPanel()
        {
            settingsPanel = BuildModal("Menu Settings", out settingsContent);
            Transform panel = settingsContent;
            PremiumCanvasUIFactory.CreateText(panel, "Settings Heading",
                "إعدادات اللعبة", "GAME SETTINGS",
                new Vector2(0.08f, 0.83f), new Vector2(0.92f, 0.94f),
                Vector2.zero, Vector2.zero, 30f,
                Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

            PremiumCanvasUIFactory.CreateText(panel, "Quality Heading",
                "جودة الرسوم", "GRAPHICS QUALITY",
                new Vector2(0.08f, 0.69f), new Vector2(0.92f, 0.77f),
                Vector2.zero, Vector2.zero, 18f,
                new Color(0.8f, 0.73f, 0.96f), TextAlignmentOptions.Center);
            PremiumCanvasUIFactory.CreateButton(panel, "Quality Performance",
                "أداء", "PERFORMANCE",
                new Vector2(0.08f, 0.59f), new Vector2(0.34f, 0.68f),
                Vector2.zero, Vector2.zero, () => settings?.SetQualityPreset(MobileQualityPreset.Performance));
            PremiumCanvasUIFactory.CreateButton(panel, "Quality Balanced",
                "متوازن", "BALANCED",
                new Vector2(0.37f, 0.59f), new Vector2(0.63f, 0.68f),
                Vector2.zero, Vector2.zero, () => settings?.SetQualityPreset(MobileQualityPreset.Balanced));
            PremiumCanvasUIFactory.CreateButton(panel, "Quality High",
                "عالٍ", "HIGH",
                new Vector2(0.66f, 0.59f), new Vector2(0.92f, 0.68f),
                Vector2.zero, Vector2.zero, () => settings?.SetQualityPreset(MobileQualityPreset.High));

            PremiumCanvasUIFactory.CreateText(panel, "Frame Rate Heading",
                "معدل الإطارات", "FRAME RATE",
                new Vector2(0.08f, 0.48f), new Vector2(0.48f, 0.56f),
                Vector2.zero, Vector2.zero, 18f,
                new Color(0.8f, 0.73f, 0.96f), TextAlignmentOptions.Center);
            PremiumCanvasUIFactory.CreateButton(panel, "30 FPS",
                "30 إطار", "30 FPS",
                new Vector2(0.52f, 0.48f), new Vector2(0.70f, 0.56f),
                Vector2.zero, Vector2.zero, () => settings?.SetTargetFrameRate(30));
            PremiumCanvasUIFactory.CreateButton(panel, "60 FPS",
                "60 إطار", "60 FPS",
                new Vector2(0.73f, 0.48f), new Vector2(0.92f, 0.56f),
                Vector2.zero, Vector2.zero, () => settings?.SetTargetFrameRate(60));

            PremiumCanvasUIFactory.CreateText(panel, "Music Heading",
                "الموسيقى", "MUSIC",
                new Vector2(0.08f, 0.39f), new Vector2(0.3f, 0.45f),
                Vector2.zero, Vector2.zero, 16f,
                Color.white, TextAlignmentOptions.Center);
            PremiumCanvasUIFactory.CreateSlider(panel, "Music Level",
                new Vector2(0.33f, 0.39f), new Vector2(0.92f, 0.45f),
                Vector2.zero, Vector2.zero, 0f, 1f,
                GameSettingsController.VolumeFor(AudioChannelKind.Music),
                value => settings?.SetMusicVolume(value));

            PremiumCanvasUIFactory.CreateText(panel, "Effects Heading",
                "المؤثرات", "SOUND EFFECTS",
                new Vector2(0.08f, 0.30f), new Vector2(0.3f, 0.36f),
                Vector2.zero, Vector2.zero, 16f,
                Color.white, TextAlignmentOptions.Center);
            PremiumCanvasUIFactory.CreateSlider(panel, "Effects Level",
                new Vector2(0.33f, 0.30f), new Vector2(0.92f, 0.36f),
                Vector2.zero, Vector2.zero, 0f, 1f,
                GameSettingsController.VolumeFor(AudioChannelKind.SoundEffects),
                value => settings?.SetEffectsVolume(value));

            PremiumCanvasUIFactory.CreateText(panel, "Ambience Heading",
                "الأجواء", "AMBIENCE",
                new Vector2(0.08f, 0.21f), new Vector2(0.3f, 0.27f),
                Vector2.zero, Vector2.zero, 16f,
                Color.white, TextAlignmentOptions.Center);
            PremiumCanvasUIFactory.CreateSlider(panel, "Ambience Level",
                new Vector2(0.33f, 0.21f), new Vector2(0.92f, 0.27f),
                Vector2.zero, Vector2.zero, 0f, 1f,
                GameSettingsController.VolumeFor(AudioChannelKind.Ambience),
                value => settings?.SetAmbienceVolume(value));

            PremiumCanvasUIFactory.CreateButton(panel, "Settings Save",
                "حفظ وإغلاق", "SAVE & CLOSE",
                new Vector2(0.25f, 0.07f), new Vector2(0.75f, 0.17f),
                Vector2.zero, Vector2.zero, () =>
                {
                    settings?.SaveSettings();
                    SetPanelVisible(settingsPanel, false);
                }, true);
        }

        private GameObject BuildModal(string name, out RectTransform contentRoot)
        {
            RectTransform overlay = PremiumCanvasUIFactory.CreateRect(safeArea, name + " Overlay",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image shade = overlay.gameObject.AddComponent<Image>();
            shade.color = new Color(0.005f, 0.01f, 0.025f, 0.82f);
            shade.raycastTarget = true;
            RectTransform panel = PremiumCanvasUIFactory.CreateRect(overlay, name + " Panel",
                new Vector2(0.23f, 0.20f), new Vector2(0.77f, 0.80f),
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

        private void RequestNewGame()
        {
            menu?.UiRequestNewGame();
        }

        private void ToggleLanguage()
        {
            GameLocale.SetLanguage(GameLocale.CurrentLanguage == GameLanguage.Arabic
                ? GameLanguage.English : GameLanguage.Arabic);
            RefreshInterface(true);
        }

        private void SetPanelVisible(GameObject panel, bool visible)
        {
            if (panel != null) panel.SetActive(visible);
        }

        private void RefreshInterface(bool force)
        {
            if (menu == null) return;

            bool rightToLeft = GameLocale.IsRightToLeft;
            if (force || previousRightToLeft != rightToLeft)
            {
                previousRightToLeft = rightToLeft;
                if (menuPanel != null)
                {
                    menuPanel.anchorMin = rightToLeft
                        ? new Vector2(0.535f, 0.055f) : new Vector2(0.035f, 0.055f);
                    menuPanel.anchorMax = rightToLeft
                        ? new Vector2(0.965f, 0.945f) : new Vector2(0.465f, 0.945f);
                }
                if (titleText != null) titleText.text = GameLocale.Text("أصداء الصدع", "ECHOES OF THE RIFT");
                if (subtitleText != null) subtitleText.text = GameLocale.Text(
                    "حين يستيقظ الصدع، يتردد صدى العالم.",
                    "WHEN THE RIFT AWAKENS, THE WORLD ANSWERS.");
                if (newGameText != null) newGameText.text = GameLocale.Text("بدء رحلة جديدة", "BEGIN NEW JOURNEY");
                if (continueText != null) continueText.text = GameLocale.Text("متابعة الرحلة", "CONTINUE JOURNEY");
                if (languageText != null) languageText.text = GameLocale.Text("English", "العربية");
            }

            if (continueButton != null)
                continueButton.interactable = menu.ContinueAvailable && !menu.IsLoading;
            if (statusText != null)
            {
                statusText.text = string.IsNullOrEmpty(menu.StatusMessage)
                    ? string.Empty : menu.StatusMessage;
            }

            if (overwritePanel != null)
                overwritePanel.SetActive(menu.IsOverwriteConfirmationOpen);
            if (creditsPanel != null)
                creditsPanel.SetActive(menu.IsCreditsOpen);

            for (int i = 0; i < slotButtons.Length; i++)
            {
                if (slotButtons[i] == null) continue;
                int slot = i + 1;
                bool hasSave = SaveService.HasValidSaveInSlot(slot);
                RTLTextMeshPro label = slotButtons[i].GetComponentInChildren<RTLTextMeshPro>();
                if (label != null)
                    label.text = GameLocale.Text(
                        "الخانة " + slot + (hasSave ? " • محفوظ" : " • فارغة"),
                        "SLOT " + slot + (hasSave ? " • SAVED" : " • EMPTY"));
                slotButtons[i].interactable = !menu.IsLoading;
            }
        }

        private static Sprite panelSprite;

        private static Sprite GetPanelSprite()
        {
            if (panelSprite != null) return panelSprite;
            // A private copy avoids relying on built-in editor-only UI sprites at runtime.
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                name = "EOTR Menu Panel Sprite",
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
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, 16f, 16f),
                new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(5f, 5f, 5f, 5f));
            sprite.hideFlags = HideFlags.DontSave;
            panelSprite = sprite;
            return panelSprite;
        }
    }
}