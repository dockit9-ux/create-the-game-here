using UnityEngine;
using EchoesOfTheRift.Settings;
using EchoesOfTheRift.World;
using EchoesOfTheRift.Diagnostics;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Crafting;

namespace EchoesOfTheRift.UI
{
    /// <summary>
    /// Visible Arabic-first mobile control hints. The router remains the single source of touch input.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MobileTouchControlsOverlay : MonoBehaviour
    {
        [SerializeField] private EchoesOfTheRift.Input.MobileTouchInput touchInput;
        [SerializeField] private GameSettingsController settings;
        [SerializeField] private WorldMapController worldMap;
        [SerializeField] private PerformanceDiagnosticsOverlay diagnostics;
        [SerializeField] private PlayerCraftingController crafting;
        [SerializeField] private PlayerInventoryOverlay inventoryOverlay;
        [SerializeField] private EchoesOfTheRift.Shops.PlayerEquipmentShopController shopController;
        [SerializeField] private QuestJournalOverlay questJournal;

        private Texture2D filledCircle;
        private Texture2D ringCircle;
        private GUIStyle controlLabelStyle;
        private GUIStyle hintStyle;

        public void Configure(EchoesOfTheRift.Input.MobileTouchInput input,
            GameSettingsController gameSettings, WorldMapController map,
            PerformanceDiagnosticsOverlay performance, PlayerCraftingController craftingController = null,
            PlayerInventoryOverlay inventoryPanel = null,
            EchoesOfTheRift.Shops.PlayerEquipmentShopController shop = null,
            QuestJournalOverlay journal = null)
        {
            touchInput = input;
            settings = gameSettings;
            worldMap = map;
            diagnostics = performance;
            crafting = craftingController;
            inventoryOverlay = inventoryPanel;
            shopController = shop;
            questJournal = journal;
        }

        private void Awake()
        {
            if (touchInput == null) touchInput = GetComponent<EchoesOfTheRift.Input.MobileTouchInput>();
            CreateTextures();
        }

        private void OnDestroy()
        {
            if (filledCircle != null) Destroy(filledCircle);
            if (ringCircle != null) Destroy(ringCircle);
        }

        private void CreateTextures()
        {
            filledCircle = CreateCircleTexture(false);
            ringCircle = CreateCircleTexture(true);
        }

        private static Texture2D CreateCircleTexture(bool ring)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = ring ? "EOTR Mobile Control Ring" : "EOTR Mobile Control Circle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    float outer = 1f - Mathf.SmoothStep(0.88f, 1f, radius);
                    float inner = ring ? Mathf.SmoothStep(0.70f, 0.82f, radius) : 1f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, outer * inner);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void OnGUI()
        {
            if (PremiumGameplayCanvasView.IsActive) return;
            if (touchInput == null || !Application.isMobilePlatform || settings == null)
                return;
            if (settings.IsPaused || settings.IsSettingsOpen ||
                (worldMap != null && worldMap.IsOpen) ||
                (diagnostics != null && diagnostics.IsVisible) ||
                (crafting != null && crafting.IsOpen) ||
                (inventoryOverlay != null && inventoryOverlay.IsOpen) ||
                (shopController != null && shopController.IsOpen) ||
                (questJournal != null && questJournal.IsOpen))
                return;

            EnsureStyles();
            float scale = touchInput.ControlScale;
            float radius = Mathf.Clamp(31f * scale, 24f, 44f);
            float joystickRadius = Mathf.Clamp(67f * scale, 48f, 88f);

            DrawJoystick(joystickRadius);
            DrawAction("ركض", "RUN", 0.14f, 0.88f, radius, touchInput.IsSprintHeld, new Color(0.3f, 0.72f, 0.9f));
            DrawAction("هجوم", "ATK", 0.91f, 0.18f, radius, touchInput.IsLightHeld, new Color(0.88f, 0.34f, 0.24f));
            DrawAction("اشحن", "HOLD", 0.77f, 0.18f, radius, touchInput.IsHeavyHeld, new Color(0.76f, 0.28f, 0.2f));
            DrawAction("قفز", "JUMP", 0.93f, 0.50f, radius, touchInput.IsJumpHeld, new Color(0.34f, 0.72f, 0.42f));
            DrawAction("تفادٍ", "DODGE", 0.77f, 0.50f, radius, touchInput.IsDodgeHeld, new Color(0.33f, 0.61f, 0.88f));
            DrawAction("صد", "GUARD", 0.63f, 0.18f, radius, touchInput.IsBlockHeld, new Color(0.45f, 0.62f, 0.85f));
            DrawAction("تحول", "FORM", 0.63f, 0.50f, radius, touchInput.IsTransformHeld, new Color(0.65f, 0.38f, 0.9f));
            DrawAction("قفل", "LOCK", 0.78f, 0.71f, radius, touchInput.IsLockOnHeld, new Color(0.92f, 0.72f, 0.24f));
            DrawAction("تبديل", "NEXT", 0.63f, 0.71f, radius, touchInput.IsCycleAbilityHeld, new Color(0.48f, 0.62f, 0.86f));
            DrawAction("ثانوي", "ALT", 0.93f, 0.71f, radius, touchInput.IsSecondaryAbilityHeld, new Color(0.54f, 0.44f, 0.86f));
            DrawAction("قدرة", "SKILL", 0.93f, 0.86f, radius, touchInput.IsAbilityHeld, new Color(0.72f, 0.42f, 0.9f));
            DrawAction("تفاعل", "USE", 0.78f, 0.86f, radius, touchInput.IsInteractHeld, new Color(0.3f, 0.72f, 0.62f));
            DrawCameraHint();
        }

        private void DrawJoystick(float radius)
        {
            Vector2 center = touchInput.HasMovementFinger
                ? touchInput.MovementOriginPixels
                : LogicalToScreenPoint(0.19f, 0.25f);
            float diameter = radius * 2f;
            Rect baseRect = new Rect(center.x - radius, Screen.height - center.y - radius,
                diameter, diameter);
            GUI.color = new Color(0.16f, 0.22f, 0.30f,
                touchInput.HasMovementFinger ? 0.55f : 0.26f);
            GUI.DrawTexture(baseRect, filledCircle);
            GUI.color = new Color(0.72f, 0.84f, 0.96f, 0.68f);
            GUI.DrawTexture(baseRect, ringCircle);

            Vector2 knobCenter = center;
            if (touchInput.HasMovementFinger)
                knobCenter += new Vector2(touchInput.Movement.x, -touchInput.Movement.y) * radius * 0.72f;
            float knobRadius = radius * 0.36f;
            Rect knobRect = new Rect(knobCenter.x - knobRadius,
                Screen.height - knobCenter.y - knobRadius, knobRadius * 2f, knobRadius * 2f);
            GUI.color = new Color(0.85f, 0.92f, 1f,
                touchInput.HasMovementFinger ? 0.88f : 0.52f);
            GUI.DrawTexture(knobRect, filledCircle);
            GUI.color = Color.white;
        }

        private void DrawAction(string arabic, string english, float logicalX, float logicalY,
            float radius, bool pressed, Color tint)
        {
            Vector2 center = LogicalToScreenPoint(logicalX, logicalY);
            float diameter = radius * 2f;
            Rect rect = new Rect(center.x - radius, Screen.height - center.y - radius,
                diameter, diameter);
            tint.a = pressed ? 0.88f : 0.46f;
            GUI.color = tint;
            GUI.DrawTexture(rect, filledCircle);
            GUI.color = new Color(1f, 1f, 1f, pressed ? 0.95f : 0.75f);
            GUI.DrawTexture(rect, ringCircle);
            GUI.color = Color.white;

            string label = GameLocale.CurrentLanguage == GameLanguage.Arabic ? arabic : english;
            controlLabelStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(radius * 0.43f), 9, 14);
            GUI.Label(rect, GameLocale.ForDisplay(label), controlLabelStyle);
        }

        private void DrawCameraHint()
        {
            Vector2 center = LogicalToScreenPoint(0.50f, 0.77f);
            Rect hint = new Rect(center.x - 78f, Screen.height - center.y - 15f, 156f, 30f);
            GUI.color = new Color(1f, 1f, 1f, 0.34f);
            GUI.Label(hint, GameLocale.ForDisplay(GameLocale.Text("اسحب لتحريك الكاميرا", "Drag to move camera")), hintStyle);
            GUI.color = Color.white;
        }

        private Vector2 LogicalToScreenPoint(float logicalX, float logicalY)
        {
            float scale = Mathf.Max(0.7f, touchInput.ControlScale);
            float normalizedX = 0.5f + (logicalX - 0.5f) / scale;
            float normalizedY = 0.5f + (logicalY - 0.5f) / scale;
            if (touchInput.IsLeftHandedLayout) normalizedX = 1f - normalizedX;
            normalizedX = Mathf.Clamp01(normalizedX);
            normalizedY = Mathf.Clamp01(normalizedY);
            return new Vector2(normalizedX * Screen.width, normalizedY * Screen.height);
        }

        private void EnsureStyles()
        {
            if (controlLabelStyle != null) return;
            controlLabelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white },
                wordWrap = true
            };
            hintStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                normal = { textColor = Color.white },
                wordWrap = true
            };
        }
    }
}