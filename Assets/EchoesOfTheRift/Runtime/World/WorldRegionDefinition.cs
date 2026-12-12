using UnityEngine;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.World
{
    public enum RegionKind { EnchantedForest, VolcanicWastes, FrozenHighlands, CursedSwamp, RiftCitadel }
    public enum WorldWeather { Clear, Rain, Fog, Storm, Snow, Blizzard, VolcanicAsh, RiftStorm }

    [CreateAssetMenu(menuName = "Echoes of the Rift/World/Region", fileName = "Region_")]
    public sealed class WorldRegionDefinition : ScriptableObject
    {
        [SerializeField] private string regionId = "VerdantReach";
        [SerializeField] private string displayNameArabic = "فيردانت ريتش";
        [SerializeField] private string displayNameEnglish = "Verdant Reach";
        [SerializeField] private string sceneName = "VerdantReach";
        [SerializeField] private RegionKind kind;
        [SerializeField, Min(1)] private int unlockLevel = 1;
        [SerializeField] private Color fogColor = new Color(0.2f, 0.3f, 0.25f);
        [SerializeField] private Color ambientColor = new Color(0.3f, 0.35f, 0.3f);
        [SerializeField] private WorldWeather defaultWeather;
        [SerializeField, Min(0f)] private float fogDensity = 0.006f;

        public string RegionId => regionId;
        public string DisplayNameArabic => displayNameArabic;
        public string DisplayNameEnglish => displayNameEnglish;
        public string DisplayName => GameLocale.Text(displayNameArabic, displayNameEnglish);
        public string SceneName => sceneName;
        public RegionKind Kind => kind;
        public int UnlockLevel => unlockLevel;
        public Color FogColor => fogColor;
        public Color AmbientColor => ambientColor;
        public WorldWeather DefaultWeather => defaultWeather;
        public float FogDensity => fogDensity;

        public void Configure(string id, string arabicName, string englishName, string scene, RegionKind regionKind,
            int requiredLevel, Color fog, Color ambient, WorldWeather weather, float density)
        {
            regionId = id;
            displayNameArabic = arabicName;
            displayNameEnglish = string.IsNullOrWhiteSpace(englishName) ? id : englishName.Trim();
            sceneName = scene;
            kind = regionKind;
            unlockLevel = Mathf.Max(1, requiredLevel);
            fogColor = fog;
            ambientColor = ambient;
            defaultWeather = weather;
            fogDensity = Mathf.Max(0f, density);
        }
    }
}