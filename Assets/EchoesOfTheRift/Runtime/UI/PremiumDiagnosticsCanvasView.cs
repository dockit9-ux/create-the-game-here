using UnityEngine;
using UnityEngine.UI;
using RTLTMPro;
using EchoesOfTheRift.Diagnostics;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.UI
{
    /// <summary>
    /// Canvas diagnostics presentation; PerformanceDiagnosticsOverlay remains the measurement source.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PremiumDiagnosticsCanvasView : MonoBehaviour
    {
        public static bool IsActive { get; private set; }

        [SerializeField] private PerformanceDiagnosticsOverlay diagnostics;

        private RectTransform safeArea;
        private GameObject panelRoot;
        private RTLTextMeshPro fpsText;
        private RTLTextMeshPro frameTimeText;
        private RTLTextMeshPro allocatedMemoryText;
        private RTLTextMeshPro reservedMemoryText;
        private RTLTextMeshPro enemyCountText;
        private RTLTextMeshPro bossCountText;
        private RTLTextMeshPro particleCountText;
        private RTLTextMeshPro streamingText;
        private float nextRefreshAt;

        private void Awake()
        {
            ResolveReferences();
            PremiumCanvasUIFactory.CreateCanvas(transform,
                "EOTR Premium Diagnostics Canvas", 70,
                out safeArea, out CanvasGroup canvasGroup);
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
            BuildInterface();
            RefreshMetrics();
        }

        private void OnEnable()
        {
            IsActive = true;
        }

        private void OnDisable()
        {
            IsActive = false;
        }

        public void Configure(PerformanceDiagnosticsOverlay source)
        {
            diagnostics = source;
            RefreshMetrics();
        }

        private void ResolveReferences()
        {
            if (diagnostics == null)
                diagnostics = FindFirstObjectByType<PerformanceDiagnosticsOverlay>();
        }

        private void Update()
        {
            if (safeArea != null)
                PremiumCanvasUIFactory.ApplySafeArea(safeArea);

            bool visible = diagnostics != null && diagnostics.IsVisible;
            if (panelRoot != null && panelRoot.activeSelf != visible)
            {
                panelRoot.SetActive(visible);
                if (visible) RefreshMetrics();
            }

            if (visible && Time.unscaledTime >= nextRefreshAt)
            {
                nextRefreshAt = Time.unscaledTime + 0.45f;
                RefreshMetrics();
            }
        }

        private void BuildInterface()
        {
            RectTransform overlay = PremiumCanvasUIFactory.CreateRect(safeArea,
                "Performance Diagnostics Overlay",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image shade = overlay.gameObject.AddComponent<Image>();
            shade.color = new Color(0.002f, 0.006f, 0.018f, 0.84f);
            shade.raycastTarget = true;

            Image panelImage = PremiumCanvasUIFactory.CreatePanel(overlay,
                "Performance Diagnostics Glass Panel",
                new Vector2(0.16f, 0.16f), new Vector2(0.84f, 0.84f),
                Vector2.zero, Vector2.zero,
                new Color(0.035f, 0.055f, 0.105f, 0.99f), true, true);
            RectTransform panel = panelImage.rectTransform;

            PremiumCanvasUIFactory.CreateText(panel, "Diagnostics Title",
                "قياس الأداء المباشر", "LIVE PERFORMANCE DIAGNOSTICS",
                new Vector2(0.06f, 0.86f), new Vector2(0.78f, 0.97f),
                Vector2.zero, Vector2.zero, 25f,
                new Color(0.95f, 0.94f, 1f), TextAlignmentOptions.Center,
                FontStyles.Bold);
            PremiumCanvasUIFactory.CreateButton(panel, "Close Diagnostics",
                "إغلاق", "CLOSE",
                new Vector2(0.81f, 0.875f), new Vector2(0.96f, 0.965f),
                Vector2.zero, Vector2.zero, CloseDiagnostics);

            fpsText = CreateMetric(panel, "FPS Metric",
                "الإطارات في الثانية", "FRAMES PER SECOND", 0.74f);
            frameTimeText = CreateMetric(panel, "Frame Time Metric",
                "زمن الإطار", "FRAME TIME", 0.64f);
            allocatedMemoryText = CreateMetric(panel, "Allocated Memory Metric",
                "الذاكرة المستخدمة", "ALLOCATED MEMORY", 0.54f);
            reservedMemoryText = CreateMetric(panel, "Reserved Memory Metric",
                "الذاكرة المحجوزة", "RESERVED MEMORY", 0.44f);
            enemyCountText = CreateMetric(panel, "Active Enemies Metric",
                "الأعداء النشطون", "ACTIVE ENEMIES", 0.34f);
            bossCountText = CreateMetric(panel, "Active Bosses Metric",
                "الزعماء النشطون", "ACTIVE BOSSES", 0.24f);
            particleCountText = CreateMetric(panel, "Particle Systems Metric",
                "أنظمة الجسيمات العاملة", "PLAYING PARTICLE SYSTEMS", 0.14f);

            streamingText = PremiumCanvasUIFactory.CreateText(panel,
                "Region Streaming Metric",
                "تحميل المنطقة: —", "REGION STREAMING: —",
                new Vector2(0.04f, 0.035f), new Vector2(0.96f, 0.095f),
                Vector2.zero, Vector2.zero, 15f,
                new Color(0.77f, 0.83f, 0.94f), TextAlignmentOptions.Center);

            panelRoot = overlay.gameObject;
            panelRoot.SetActive(false);
        }

        private RTLTextMeshPro CreateMetric(Transform parent, string name,
            string arabicLabel, string englishLabel, float y)
        {
            PremiumCanvasUIFactory.CreateText(parent, name + " Label",
                arabicLabel, englishLabel,
                new Vector2(0.06f, y), new Vector2(0.64f, y + 0.075f),
                Vector2.zero, Vector2.zero, 17f,
                new Color(0.79f, 0.85f, 0.96f), TextAlignmentOptions.Center);
            Image background = PremiumCanvasUIFactory.CreatePanel(parent, name + " Background",
                new Vector2(0.67f, y - 0.005f), new Vector2(0.94f, y + 0.075f),
                Vector2.zero, Vector2.zero,
                new Color(0.012f, 0.022f, 0.05f, 0.96f));
            return PremiumCanvasUIFactory.CreateText(background.transform, name + " Value",
                "—", "—", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, 18f,
                Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        }

        private void RefreshMetrics()
        {
            if (diagnostics == null) return;

            if (fpsText != null)
                fpsText.text = diagnostics.DisplayedFps.ToString("F1");
            if (frameTimeText != null)
                frameTimeText.text = diagnostics.DisplayedFrameMilliseconds.ToString("F2") + " ms";
            if (allocatedMemoryText != null)
                allocatedMemoryText.text = ToMegabytes(diagnostics.AllocatedMemoryBytes);
            if (reservedMemoryText != null)
                reservedMemoryText.text = ToMegabytes(diagnostics.ReservedMemoryBytes);
            if (enemyCountText != null)
                enemyCountText.text = diagnostics.ActiveEnemies.ToString();
            if (bossCountText != null)
                bossCountText.text = diagnostics.ActiveBosses.ToString();
            if (particleCountText != null)
                particleCountText.text = diagnostics.ActiveParticleSystems.ToString();
            if (streamingText != null)
                streamingText.text = PremiumCanvasUIFactory.Localized("تحميل المنطقة: ", "REGION STREAMING: ") +
                    (diagnostics.IsRegionLoading
                        ? PremiumCanvasUIFactory.Localized("جارٍ التحميل", "LOADING")
                        : PremiumCanvasUIFactory.Localized("مستقر", "IDLE"));
        }

        private void CloseDiagnostics()
        {
            diagnostics?.SetVisible(false);
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private static string ToMegabytes(long bytes)
        {
            return (bytes / (1024f * 1024f)).ToString("F1") + " MB";
        }
    }
}
