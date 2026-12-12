using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.InputSystem;
using EchoesOfTheRift.AI;
using EchoesOfTheRift.Bosses;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.World;
using EchoesOfTheRift.UI;

namespace EchoesOfTheRift.Diagnostics
{
    [DisallowMultipleComponent]
    public sealed class PerformanceDiagnosticsOverlay : MonoBehaviour
    {
        private const int SampleCapacity = 90;
        [SerializeField] private WorldRegionLoader regionLoader;
        [SerializeField] private bool visible;
        [SerializeField, Min(0.1f)] private float sampleInterval = 0.5f;

        private readonly float[] frameSamples = new float[SampleCapacity];
        private int sampleIndex;
        private int sampleCount;
        private float frameSampleSum;
        private float nextMetricsTime;
        private float displayedFps;
        private float displayedFrameMilliseconds;
        private long allocatedMemoryBytes;
        private long reservedMemoryBytes;
        private int activeEnemies;
        private int activeBosses;
        private int activeParticleSystems;
        private GUIStyle headingStyle;
        private GUIStyle detailStyle;

        public bool IsVisible => visible;
        public float DisplayedFps => displayedFps;
        public float DisplayedFrameMilliseconds => displayedFrameMilliseconds;
        public int ActiveEnemies => activeEnemies;
        public int ActiveBosses => activeBosses;
        public int ActiveParticleSystems => activeParticleSystems;
        public long AllocatedMemoryBytes => allocatedMemoryBytes;
        public long ReservedMemoryBytes => reservedMemoryBytes;
        public bool IsRegionLoading => regionLoader != null && regionLoader.IsLoading;

        public void Configure(WorldRegionLoader loader) { regionLoader = loader; }

        public void SetVisible(bool value)
        {
            visible = value;
            if (visible) CollectMetrics();
        }

        private void Update()
        {
            float frameTime = Time.unscaledDeltaTime;
            if (frameTime > 0f && !float.IsNaN(frameTime) && !float.IsInfinity(frameTime))
            {
                if (sampleCount == SampleCapacity)
                    frameSampleSum -= frameSamples[sampleIndex];
                else
                    sampleCount++;

                frameSamples[sampleIndex] = frameTime;
                frameSampleSum += frameTime;
                sampleIndex = (sampleIndex + 1) % SampleCapacity;
            }

            if (visible && Time.unscaledTime >= nextMetricsTime)
            {
                nextMetricsTime = Time.unscaledTime + Mathf.Max(0.1f, sampleInterval);
                CollectMetrics();
            }

#if UNITY_EDITOR
            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
                SetVisible(!visible);
#endif
        }

        private void CollectMetrics()
        {
            if (sampleCount > 0)
            {
                float averageFrameTime = frameSampleSum / sampleCount;
                displayedFrameMilliseconds = averageFrameTime * 1000f;
                displayedFps = averageFrameTime > 0f ? 1f / averageFrameTime : 0f;
            }

            allocatedMemoryBytes = Profiler.GetTotalAllocatedMemoryLong();
            reservedMemoryBytes = Profiler.GetTotalReservedMemoryLong();
            activeEnemies = FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None).Length;
            activeBosses = FindObjectsByType<BossBrain>(FindObjectsSortMode.None).Length;

            ParticleSystem[] systems = FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None);
            int playing = 0;
            for (int index = 0; index < systems.Length; index++)
                if (systems[index] != null && systems[index].isPlaying)
                    playing++;
            activeParticleSystems = playing;
        }

        private void OnGUI()
        {
            if (PremiumDiagnosticsCanvasView.IsActive) return;
            Rect safe = Screen.safeArea;
            float top = Screen.height - safe.yMax;
            Rect toggle = new Rect(GameLocale.IsRightToLeft ? safe.x + 12f : safe.xMax - 132f, top + 60f, 120f, 34f);
            if (GUI.Button(toggle, GameLocale.ForDisplay(GameLocale.Text("تشخيص الأداء", "Performance"))))
                SetVisible(!visible);
            if (!visible) return;

            EnsureStyles();
            GameLocale.ApplyTextAlignment(headingStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            GameLocale.ApplyTextAlignment(detailStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            float width = Mathf.Min(350f, safe.width - 24f);
            Rect panel = new Rect(GameLocale.IsRightToLeft ? safe.x + 12f : safe.xMax - width - 12f, top + 102f, width,
                Mathf.Min(254f, safe.height - 114f));
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + 12f, panel.y + 8f, panel.width - 24f, 26f),
                GameLocale.ForDisplay(GameLocale.Text("قياس الأداء المباشر", "Live Performance Diagnostics")), headingStyle);

            Color performanceColor = displayedFps >= 58f ? new Color(0.3f, 0.9f, 0.45f)
                : displayedFps >= 30f ? new Color(1f, 0.78f, 0.25f)
                : new Color(1f, 0.38f, 0.32f);
            GUI.color = performanceColor;
            GUI.Label(new Rect(panel.x + 12f, panel.y + 38f, panel.width - 24f, 28f),
                GameLocale.ForDisplay("FPS: " + displayedFps.ToString("F1") + "   •   " +
                displayedFrameMilliseconds.ToString("F2") + " ms/frame"), headingStyle);
            GUI.color = Color.white;

            float y = panel.y + 72f;
            const float rowHeight = 25f;
            DrawMetric(panel, ref y, rowHeight, GameLocale.Text("الذاكرة المحجوزة", "Reserved memory"),
                ToMegabytes(reservedMemoryBytes));
            DrawMetric(panel, ref y, rowHeight, GameLocale.Text("الذاكرة المستخدمة", "Allocated memory"),
                ToMegabytes(allocatedMemoryBytes));
            DrawMetric(panel, ref y, rowHeight, GameLocale.Text("الأعداء النشطون", "Active enemies"),
                activeEnemies.ToString());
            DrawMetric(panel, ref y, rowHeight, GameLocale.Text("الزعماء النشطون", "Active bosses"),
                activeBosses.ToString());
            DrawMetric(panel, ref y, rowHeight, GameLocale.Text("أنظمة الجسيمات", "Playing particle systems"),
                activeParticleSystems.ToString());
            DrawMetric(panel, ref y, rowHeight, GameLocale.Text("تحميل المنطقة", "Region streaming"),
                regionLoader != null && regionLoader.IsLoading
                    ? GameLocale.Text("جارٍ التحميل", "Loading")
                    : GameLocale.Text("مستقر", "Idle"));

            GUI.Label(new Rect(panel.x + 12f, panel.yMax - 23f, panel.width - 24f, 18f),
                GameLocale.ForDisplay(GameLocale.Text("قراءات وقت التشغيل؛ ليست اختباراً للهاتف المستهدف.",
                    "Runtime readings; not a target-device acceptance test.")), detailStyle);
        }

        private void EnsureStyles()
        {
            if (headingStyle != null) return;
            headingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 54, 12, 18),
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            detailStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 76, 9, 13),
                wordWrap = true
            };
        }

        private void DrawMetric(Rect panel, ref float y, float rowHeight, string label, string value)
        {
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? panel.x + 122f : panel.x + 12f, y, panel.width - 138f, rowHeight), GameLocale.ForDisplay(label), detailStyle);
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? panel.x + 12f : panel.xMax - 122f, y, 110f, rowHeight), GameLocale.ForDisplay(value), detailStyle);
            y += rowHeight;
        }

        private static string ToMegabytes(long bytes)
        {
            return (bytes / (1024f * 1024f)).ToString("F1") + " MB";
        }
    }
}