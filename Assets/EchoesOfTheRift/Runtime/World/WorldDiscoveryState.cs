using System;
using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class WorldDiscoveryState : MonoBehaviour
    {
        [SerializeField] private WorldRegionDefinition[] knownRegions;
        [SerializeField] private WorldMapLocationDefinition[] knownLocations;
        [SerializeField] private List<string> discoveredRegionIds = new List<string>();
        [SerializeField] private List<string> discoveredLocationIds = new List<string>();
        public event Action<string> RegionDiscovered;
        public event Action<string> LocationDiscovered;
        public IReadOnlyList<string> DiscoveredRegionIds => discoveredRegionIds;
        public IReadOnlyList<string> DiscoveredLocationIds => discoveredLocationIds;

        public void Configure(WorldRegionDefinition[] regions, WorldMapLocationDefinition[] locations = null)
        {
            knownRegions = regions;
            knownLocations = locations;
            if (discoveredRegionIds == null) discoveredRegionIds = new List<string>();
            if (discoveredLocationIds == null) discoveredLocationIds = new List<string>();
        }

        public bool IsDiscovered(string regionId)
        {
            return !string.IsNullOrEmpty(regionId) && discoveredRegionIds.Contains(regionId);
        }

        public bool MarkDiscovered(string regionId)
        {
            if (FindRegion(regionId) == null || IsDiscovered(regionId)) return false;
            discoveredRegionIds.Add(regionId);
            RegionDiscovered?.Invoke(regionId);
            return true;
        }

        public bool IsLocationDiscovered(string locationId)
        {
            return !string.IsNullOrEmpty(locationId) && discoveredLocationIds.Contains(locationId);
        }

        public bool MarkLocationDiscovered(string locationId)
        {
            if (FindLocation(locationId) == null || IsLocationDiscovered(locationId)) return false;
            discoveredLocationIds.Add(locationId);
            LocationDiscovered?.Invoke(locationId);
            return true;
        }

        public void Capture(GameSaveData data)
        {
            if (data == null) return;
            data.discoveredRegionIds = discoveredRegionIds.ToArray();
            data.discoveredLocationIds = discoveredLocationIds.ToArray();
        }

        public void Restore(GameSaveData data)
        {
            discoveredRegionIds.Clear();
            if (data != null && data.discoveredRegionIds != null)
            {
                for (int index = 0; index < data.discoveredRegionIds.Length; index++)
                {
                    string id = data.discoveredRegionIds[index];
                    if (FindRegion(id) != null && !discoveredRegionIds.Contains(id))
                        discoveredRegionIds.Add(id);
                }
            }
            if (FindRegion("VerdantReach") != null && !discoveredRegionIds.Contains("VerdantReach"))
                discoveredRegionIds.Add("VerdantReach");

            discoveredLocationIds.Clear();
            if (data != null && data.discoveredLocationIds != null)
            {
                for (int index = 0; index < data.discoveredLocationIds.Length; index++)
                {
                    string id = data.discoveredLocationIds[index];
                    if (FindLocation(id) != null && !discoveredLocationIds.Contains(id))
                        discoveredLocationIds.Add(id);
                }
            }
        }

        private WorldMapLocationDefinition FindLocation(string id)
        {
            if (knownLocations == null) return null;
            for (int index = 0; index < knownLocations.Length; index++)
                if (knownLocations[index] != null && knownLocations[index].LocationId == id)
                    return knownLocations[index];
            return null;
        }

        private WorldRegionDefinition FindRegion(string id)
        {
            if (knownRegions == null) return null;
            for (int index = 0; index < knownRegions.Length; index++)
                if (knownRegions[index] != null && knownRegions[index].RegionId == id)
                    return knownRegions[index];
            return null;
        }
    }
}