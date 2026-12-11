using UnityEngine;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.World
{
    public enum MapLocationKind
    {
        Landmark,
        Shrine,
        Quest,
        Boss,
        LockedArea,
        Cave,
        Dungeon,
        Secret,
        Village
    }

    [CreateAssetMenu(menuName = "Echoes of the Rift/World/Map Location", fileName = "MapLocation_")]
    public sealed class WorldMapLocationDefinition : ScriptableObject
    {
        [SerializeField] private string locationId = "location.new";
        [SerializeField] private string regionId = "VerdantReach";
        [SerializeField] private string displayNameArabic = "موقع جديد";
        [SerializeField] private string displayNameEnglish = "New Location";
        [SerializeField] private MapLocationKind kind;
        [SerializeField] private Vector3 worldPosition;
        [SerializeField] private Vector3 fastTravelPosition;
        [SerializeField] private Vector3 fastTravelEulerAngles;
        [SerializeField] private bool isFastTravelPoint;

        public string LocationId => locationId;
        public string RegionId => regionId;
        public string DisplayName => GameLocale.Text(displayNameArabic, displayNameEnglish);
        public string DisplayNameArabic => displayNameArabic;
        public string DisplayNameEnglish => displayNameEnglish;
        public MapLocationKind Kind => kind;
        public Vector3 WorldPosition => worldPosition;
        public Vector3 FastTravelPosition => fastTravelPosition;
        public Quaternion FastTravelRotation => Quaternion.Euler(fastTravelEulerAngles);
        public bool IsFastTravelPoint => isFastTravelPoint && kind == MapLocationKind.Shrine;

        public void Configure(string id, string region, string arabicName, string englishName,
            MapLocationKind locationKind, Vector3 markerPosition, Vector3 travelPosition,
            Vector3 travelEulerAngles, bool fastTravel)
        {
            locationId = id;
            regionId = region;
            displayNameArabic = arabicName;
            displayNameEnglish = englishName;
            kind = locationKind;
            worldPosition = markerPosition;
            fastTravelPosition = travelPosition;
            fastTravelEulerAngles = travelEulerAngles;
            isFastTravelPoint = fastTravel && locationKind == MapLocationKind.Shrine;
        }
    }
}