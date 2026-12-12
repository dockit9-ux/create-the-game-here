using System;
using System.Collections.Generic;
using RTLTMPro;
using UnityEngine;

namespace EchoesOfTheRift.Localization
{
    public enum GameLanguage { Arabic = 0, English = 1 }

    [Serializable]
    public sealed class LocalizedLine
    {
        [TextArea(2, 4)] public string arabic;
        [TextArea(2, 4)] public string english;

        public string Resolve()
        {
            return GameLocale.CurrentLanguage == GameLanguage.English &&
                   !string.IsNullOrWhiteSpace(english) ? english : arabic;
        }
    }

    /// <summary>
    /// Offline language selection and Arabic shaping for the current IMGUI presentation layer.
    /// Final Canvas/TMP screens should use RTLTextMeshPro components with the same raw localized strings.
    /// </summary>
    public static class GameLocale
    {
        private const string PreferenceKey = "eotr.language";
        private const int MaximumCachedStrings = 2048;

        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, string> DisplayCache =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public static event Action<GameLanguage> LanguageChanged;

        public static GameLanguage CurrentLanguage =>
            (GameLanguage)Mathf.Clamp(PlayerPrefs.GetInt(PreferenceKey, 0), 0, 1);

        public static bool IsRightToLeft => CurrentLanguage == GameLanguage.Arabic;

        /// <summary>Returns the raw translation. Shape only at the actual text-rendering boundary.</summary>
        public static string Text(string arabic, string english)
        {
            return CurrentLanguage == GameLanguage.English
                ? (string.IsNullOrWhiteSpace(english) ? arabic : english)
                : arabic;
        }

        /// <summary>
        /// Applies Arabic glyph shaping and bidirectional reordering before an IMGUI label/button
        /// renders. The cache avoids rebuilding the same display string every GUI frame.
        /// </summary>
        public static string ForDisplay(string value)
        {
            if (string.IsNullOrEmpty(value) || !ContainsArabic(value))
                return value;

            lock (CacheLock)
            {
                if (DisplayCache.TryGetValue(value, out string cached))
                    return cached;

                if (DisplayCache.Count >= MaximumCachedStrings)
                    DisplayCache.Clear();

                var output = new FastStringBuilder(Mathf.Max(32, value.Length * 2));
                RTLSupport.FixRTL(value, output,
                    farsi: false, fixTextTags: true, preserveNumbers: true);
                output.Reverse();

                string shaped = output.ToString();
                DisplayCache[value] = shaped;
                return shaped;
            }
        }

        public static void ApplyTextAlignment(
            GUIStyle style,
            TextAnchor leftToRight,
            TextAnchor rightToLeft)
        {
            if (style != null)
                style.alignment = IsRightToLeft ? rightToLeft : leftToRight;
        }

        /// <summary>Mirrors an x-position inside its parent rectangle for RTL layouts.</summary>
        public static float DirectionalX(float leftToRightX, float width, float parentLeft, float parentWidth)
        {
            if (!IsRightToLeft) return leftToRightX;
            float offset = leftToRightX - parentLeft;
            return parentLeft + parentWidth - offset - width;
        }

        private static bool ContainsArabic(string value)
        {
            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                if ((character >= '\u0600' && character <= '\u06FF') ||
                    (character >= '\u0750' && character <= '\u077F') ||
                    (character >= '\u08A0' && character <= '\u08FF') ||
                    (character >= '\uFB50' && character <= '\uFDFF') ||
                    (character >= '\uFE70' && character <= '\uFEFF'))
                    return true;
            }
            return false;
        }

        public static void SetLanguage(GameLanguage language)
        {
            PlayerPrefs.SetInt(PreferenceKey, (int)language);
            PlayerPrefs.Save();

            lock (CacheLock)
                DisplayCache.Clear();

            LanguageChanged?.Invoke(language);
        }

        public static void RestoreLanguageIndex(int index) =>
            SetLanguage(index == (int)GameLanguage.English ? GameLanguage.English : GameLanguage.Arabic);
    }
}
