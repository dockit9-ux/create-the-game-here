using System;
using System.Collections.Generic;
using TMPro;
using RTLTMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace EchoesOfTheRift.UI
{
    /// <summary>Shared uGUI/TMP helpers for the premium, safe-area-aware runtime interface.</summary>
    public static class PremiumCanvasUIFactory
    {
        private static Sprite roundedSprite;
        private static TMP_FontAsset runtimeArabicFont;
        private static bool fontResolved;

        public static Canvas CreateCanvas(Transform owner, string name, int sortingOrder,
            out RectTransform safeArea, out CanvasGroup canvasGroup)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            root.transform.SetParent(owner, false);

            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;

            canvasGroup = root.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;

            EnsureEventSystem();

            safeArea = CreateRect(root.transform, "Safe Area",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            ApplySafeArea(safeArea);
            return canvas;
        }

        public static void ApplySafeArea(RectTransform target)
        {
            if (target == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect area = Screen.safeArea;
            target.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            target.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            target.offsetMin = Vector2.zero;
            target.offsetMax = Vector2.zero;
        }

        public static RectTransform CreateRect(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            Vector2? pivot = null)
        {
            var child = new GameObject(name, typeof(RectTransform));
            RectTransform rect = child.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            rect.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            return rect;
        }

        public static Image CreatePanel(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            Color color, bool raycastTarget = false, bool addOutline = false)
        {
            RectTransform rect = CreateRect(parent, name, anchorMin, anchorMax, offsetMin, offsetMax);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = RoundedSprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = raycastTarget;
            if (addOutline)
            {
                Outline outline = rect.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.75f, 0.64f, 1f, 0.34f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
                outline.useGraphicAlpha = true;
            }
            return image;
        }

        public static RTLTextMeshPro CreateText(Transform parent, string name, string arabic,
            string english, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin,
            Vector2 offsetMax, float fontSize, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center,
            FontStyles style = FontStyles.Normal)
        {
            RectTransform rect = CreateRect(parent, name, anchorMin, anchorMax, offsetMin, offsetMax);
            RTLTextMeshPro text = rect.gameObject.AddComponent<RTLTextMeshPro>();
            TMP_FontAsset font = ResolveArabicFont();
            if (font != null) text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.fontStyle = style;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            text.PreserveNumbers = true;
            text.Farsi = false;
            text.FixTags = true;
            text.text = GameLocaleText(arabic, english);
            return text;
        }

        public static Button CreateButton(Transform parent, string name, string arabic,
            string english, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Action onClick,
            bool primary = false)
        {
            RectTransform rect = CreateRect(parent, name, anchorMin, anchorMax, offsetMin, offsetMax);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = RoundedSprite;
            image.type = Image.Type.Sliced;
            image.color = primary
                ? new Color(0.37f, 0.23f, 0.58f, 0.98f)
                : new Color(0.10f, 0.16f, 0.27f, 0.96f);
            image.raycastTarget = true;

            Outline outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = primary
                ? new Color(0.83f, 0.69f, 1f, 0.55f)
                : new Color(0.54f, 0.69f, 0.92f, 0.26f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.useGraphicAlpha = true;

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.12f, 1.28f, 1f);
            colors.pressedColor = new Color(0.73f, 0.76f, 0.91f, 1f);
            colors.selectedColor = new Color(1.08f, 1.04f, 1.2f, 1f);
            colors.disabledColor = new Color(0.52f, 0.56f, 0.64f, 0.55f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.12f;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            CreateText(rect, name + " Label", arabic, english,
                new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.92f),
                Vector2.zero, Vector2.zero, primary ? 25f : 22f,
                new Color(0.95f, 0.96f, 1f), TextAlignmentOptions.Center,
                primary ? FontStyles.Bold : FontStyles.Normal);
            return button;
        }

        public static Slider CreateSlider(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            float minimum, float maximum, float initialValue, Action<float> changed)
        {
            RectTransform root = CreateRect(parent, name, anchorMin, anchorMax, offsetMin, offsetMax);
            RectTransform background = CreateRect(root, "Track",
                new Vector2(0f, 0.36f), new Vector2(1f, 0.64f),
                Vector2.zero, Vector2.zero);
            Image backgroundImage = background.gameObject.AddComponent<Image>();
            backgroundImage.sprite = RoundedSprite;
            backgroundImage.type = Image.Type.Sliced;
            backgroundImage.color = new Color(0.055f, 0.08f, 0.14f, 1f);
            backgroundImage.raycastTarget = true;

            RectTransform fillArea = CreateRect(root, "Fill Area",
                new Vector2(0f, 0.36f), new Vector2(1f, 0.64f),
                new Vector2(4f, 0f), new Vector2(-4f, 0f));
            RectTransform fill = CreateRect(fillArea, "Fill",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.sprite = RoundedSprite;
            fillImage.type = Image.Type.Sliced;
            fillImage.color = new Color(0.72f, 0.56f, 1f, 1f);
            fillImage.raycastTarget = false;

            RectTransform handleArea = CreateRect(root, "Handle Slide Area",
                Vector2.zero, Vector2.one, new Vector2(7f, 0f), new Vector2(-7f, 0f));
            RectTransform handle = CreateRect(handleArea, "Handle",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(-12f, -12f), new Vector2(12f, 12f));
            Image handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.sprite = RoundedSprite;
            handleImage.type = Image.Type.Sliced;
            handleImage.color = new Color(0.92f, 0.88f, 1f, 1f);
            handleImage.raycastTarget = true;

            Slider slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.minValue = minimum;
            slider.maxValue = maximum;
            slider.wholeNumbers = false;
            slider.direction = Slider.Direction.LeftToRight;
            slider.value = Mathf.Clamp(initialValue, minimum, maximum);
            slider.onValueChanged.AddListener(value => changed?.Invoke(value));
            return slider;
        }

        public static void SetBar(Image fill, float value)
        {
            if (fill == null) return;
            if (fill.type != Image.Type.Filled)
            {
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            }
            fill.fillAmount = float.IsNaN(value) || float.IsInfinity(value)
                ? 0f : Mathf.Clamp01(value);
        }

        public static string Localized(string arabic, string english)
        {
            return GameLocaleText(arabic, english);
        }

        private static string GameLocaleText(string arabic, string english)
        {
            return EchoesOfTheRift.Localization.GameLocale.Text(arabic, english);
        }

        private static TMP_FontAsset ResolveArabicFont()
        {
            if (fontResolved) return runtimeArabicFont;
            fontResolved = true;
            try
            {
                string[] installed = Font.GetOSInstalledFontNames();
                if (installed != null && installed.Length > 0)
                {
                    string selected = null;
                    string[] preferred = { "Noto Sans Arabic", "Noto Naskh Arabic", "Noto Kufi Arabic", "Tahoma", "Arial" };
                    for (int p = 0; p < preferred.Length && selected == null; p++)
                    {
                        for (int i = 0; i < installed.Length; i++)
                        {
                            if (installed[i].IndexOf(preferred[p], StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                selected = installed[i];
                                break;
                            }
                        }
                    }

                    if (!string.IsNullOrEmpty(selected))
                    {
                        Font osFont = Font.CreateDynamicFontFromOSFont(selected, 90);
                        if (osFont != null)
                        {
                            runtimeArabicFont = TMP_FontAsset.CreateFontAsset(
                                osFont, 90, 8, GlyphRenderMode.SDFAA, 1024, 1024,
                                AtlasPopulationMode.Dynamic, true);
                            if (runtimeArabicFont != null)
                                runtimeArabicFont.name = "EOTR_RuntimeArabicDynamic";
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("EOTR could not create a runtime Arabic TMP font from the installed OS fonts: " +
                    exception.Message);
            }

            if (runtimeArabicFont == null && TMP_Settings.instance != null)
                runtimeArabicFont = TMP_Settings.defaultFontAsset;
            return runtimeArabicFont;
        }

        private static Sprite RoundedSprite
        {
            get
            {
                if (roundedSprite != null) return roundedSprite;
                const int size = 64;
                const float radius = 12f;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "EOTR UI Rounded Sprite",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSave
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius);
                        float dy = Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius);
                        float ox = Mathf.Max(0f, dx);
                        float oy = Mathf.Max(0f, dy);
                        float signedDistance = Mathf.Sqrt(ox * ox + oy * oy) +
                            Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
                        byte alpha = (byte)(Mathf.Clamp01(0.5f - signedDistance) * 255f);
                        pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                roundedSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
                    new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(20f, 20f, 20f, 20f));
                roundedSprite.name = "EOTR UI Rounded Sprite";
                roundedSprite.hideFlags = HideFlags.DontSave;
                return roundedSprite;
            }
        }

        private static void EnsureEventSystem()
        {
            EventSystem eventSystem = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject eventObject = new GameObject("EOTR UI Event System",
                    typeof(EventSystem), typeof(InputSystemUIInputModule));
                eventSystem = eventObject.GetComponent<EventSystem>();
            }

            if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
            {
                BaseInputModule[] previousModules = eventSystem.GetComponents<BaseInputModule>();
                for (int i = 0; i < previousModules.Length; i++)
                    UnityEngine.Object.Destroy(previousModules[i]);
                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }
    }
}