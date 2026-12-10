using System;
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

    /// <summary>Offline language preference. Arabic is the default on first launch.</summary>
    public static class GameLocale
    {
        private const string PreferenceKey = "eotr.language";
        public static event Action<GameLanguage> LanguageChanged;
        public static GameLanguage CurrentLanguage =>
            (GameLanguage)Mathf.Clamp(PlayerPrefs.GetInt(PreferenceKey, 0), 0, 1);
        public static string Text(string arabic, string english) =>
            CurrentLanguage == GameLanguage.English ? english : arabic;
        public static void SetLanguage(GameLanguage language)
        {
            PlayerPrefs.SetInt(PreferenceKey, (int)language);
            PlayerPrefs.Save();
            LanguageChanged?.Invoke(language);
        }
        public static void RestoreLanguageIndex(int index) =>
            SetLanguage(index == (int)GameLanguage.English ? GameLanguage.English : GameLanguage.Arabic);
    }
}