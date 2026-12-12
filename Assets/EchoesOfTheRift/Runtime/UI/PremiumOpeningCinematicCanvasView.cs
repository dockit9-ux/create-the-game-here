using UnityEngine;
using UnityEngine.UI;
using RTLTMPro;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.UI
{
    /// <summary>
    /// Canvas presentation for the opening cinematic. Camera choreography and scene loading
    /// remain owned by OpeningCinematicController.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PremiumOpeningCinematicCanvasView : MonoBehaviour
    {
        public static bool IsActive { get; private set; }

        [SerializeField] private OpeningCinematicController cinematic;

        private RectTransform safeArea;
        private Image fadeOverlay;
        private GameObject captionPanel;
        private GameObject loadingPanel;
        private GameObject errorPanel;
        private Button skipButton;
        private RTLTextMeshPro captionText;
        private RTLTextMeshPro loadingText;
        private RTLTextMeshPro errorText;
        private float nextRefreshAt;

        private void Awake()
        {
            ResolveReferences();
            PremiumCanvasUIFactory.CreateCanvas(transform,
                "EOTR Premium Opening Cinematic Canvas", 80,
                out safeArea, out CanvasGroup canvasGroup);
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
            BuildInterface();
            RefreshPresentation();
        }

        private void OnEnable()
        {
            IsActive = true;
        }

        private void OnDisable()
        {
            IsActive = false;
        }

        public void Configure(OpeningCinematicController source)
        {
            cinematic = source;
            RefreshPresentation();
        }

        private void ResolveReferences()
        {
            if (cinematic == null)
                cinematic = FindFirstObjectByType<OpeningCinematicController>();
        }

        private void Update()
        {
            if (safeArea != null)
                PremiumCanvasUIFactory.ApplySafeArea(safeArea);

            if (Time.unscaledTime < nextRefreshAt) return;
            nextRefreshAt = Time.unscaledTime + 0.12f;
            RefreshPresentation();
        }

        private void BuildInterface()
        {
            RectTransform overlay = PremiumCanvasUIFactory.CreateRect(safeArea,
                "Opening Cinematic Presentation",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            fadeOverlay = overlay.gameObject.AddComponent<Image>();
            fadeOverlay.color = new Color(0.012f, 0.018f, 0.038f, 0.20f);
            fadeOverlay.raycastTarget = false;

            captionPanel = CreateGlassPanel(overlay, "Opening Caption Panel",
                new Vector2(0.06f, 0.055f), new Vector2(0.94f, 0.205f),
                new Color(0.018f, 0.028f, 0.06f, 0.68f));
            captionText = PremiumCanvasUIFactory.CreateText(captionPanel.transform,
                "Opening Cinematic Caption",
                "منذ زمنٍ بعيد، انشق نسيج العالم...",
                "Long ago, the fabric of the world was torn...",
                new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f),
                Vector2.zero, Vector2.zero, 23f,
                new Color(0.94f, 0.96f, 1f), TextAlignmentOptions.Center,
                FontStyles.Bold);

            skipButton = PremiumCanvasUIFactory.CreateButton(overlay, "Skip Opening Cinematic",
                "تخطي المقدمة", "SKIP INTRO",
                GameLocale.IsRightToLeft
                    ? new Vector2(0.035f, 0.91f) : new Vector2(0.80f, 0.91f),
                GameLocale.IsRightToLeft
                    ? new Vector2(0.20f, 0.98f) : new Vector2(0.965f, 0.98f),
                Vector2.zero, Vector2.zero, SkipIntro);

            loadingPanel = CreateGlassPanel(overlay, "Opening Loading Panel",
                new Vector2(0.18f, 0.40f), new Vector2(0.82f, 0.60f),
                new Color(0.018f, 0.028f, 0.06f, 0.94f));
            loadingText = PremiumCanvasUIFactory.CreateText(loadingPanel.transform,
                "Opening Loading Message",
                "جارٍ فتح العالم...", "OPENING THE WORLD...",
                new Vector2(0.05f, 0.12f), new Vector2(0.95f, 0.88f),
                Vector2.zero, Vector2.zero, 24f,
                new Color(0.95f, 0.94f, 1f), TextAlignmentOptions.Center,
                FontStyles.Bold);

            errorPanel = CreateGlassPanel(overlay, "Opening Error Panel",
                new Vector2(0.12f, 0.34f), new Vector2(0.88f, 0.66f),
                new Color(0.035f, 0.025f, 0.065f, 0.97f));
            errorText = PremiumCanvasUIFactory.CreateText(errorPanel.transform,
                "Opening Error Message",
                "تعذر تحميل العالم.", "Could not load the world.",
                new Vector2(0.06f, 0.48f), new Vector2(0.94f, 0.92f),
                Vector2.zero, Vector2.zero, 19f,
                new Color(1f, 0.88f, 0.90f), TextAlignmentOptions.Center);

            PremiumCanvasUIFactory.CreateButton(errorPanel.transform, "Retry Opening Scene",
                "إعادة المحاولة", "RETRY",
                new Vector2(0.23f, 0.08f), new Vector2(0.77f, 0.43f),
                Vector2.zero, Vector2.zero, RetryLoading, true);

            loadingPanel.SetActive(false);
            errorPanel.SetActive(false);
        }

        private GameObject CreateGlassPanel(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            Image panel = PremiumCanvasUIFactory.CreatePanel(parent, name,
                anchorMin, anchorMax, Vector2.zero, Vector2.zero,
                color, true, true);
            return panel.gameObject;
        }

        private void RefreshPresentation()
        {
            if (cinematic == null || captionText == null) return;

            bool error = cinematic.HasLoadError;
            bool loading = cinematic.IsLoading;
            bool completing = cinematic.IsCompleting;

            if (captionPanel != null)
                captionPanel.SetActive(!loading && !error && !completing);
            if (skipButton != null)
                skipButton.gameObject.SetActive(!loading && !error && !completing);
            if (loadingPanel != null)
                loadingPanel.SetActive(loading && !error);
            if (errorPanel != null)
                errorPanel.SetActive(error && !loading);

            if (fadeOverlay != null)
            {
                float alpha = loading ? 0.86f : error ? 0.76f : 0.16f;
                fadeOverlay.color = new Color(0.012f, 0.018f, 0.038f, alpha);
            }

            if (loadingText != null)
                loadingText.text = PremiumCanvasUIFactory.Localized(
                    "جارٍ فتح العالم...", "OPENING THE WORLD...");

            if (errorText != null && error)
                errorText.text = cinematic.LoadError;

            if (!loading && !error && !completing)
            {
                float elapsed = cinematic.SequenceElapsed;
                string caption = elapsed < 3.5f
                    ? GameLocale.Text("منذ زمنٍ بعيد، انشق نسيج العالم...",
                        "Long ago, the fabric of the world was torn...")
                    : elapsed < 7.5f
                        ? GameLocale.Text("ومن قلب الصدع، بدأ الصدى ينادي.",
                            "And from within the Rift, an echo began to call.")
                        : GameLocale.Text("كان على الحارس أن يختار مصير أثيريا.",
                            "The Warden would decide the fate of Aetheria.");
                captionText.text = caption;
            }
        }

        private void SkipIntro()
        {
            cinematic?.SkipIntro();
        }

        private void RetryLoading()
        {
            cinematic?.RetryLoading();
        }
    }
}
