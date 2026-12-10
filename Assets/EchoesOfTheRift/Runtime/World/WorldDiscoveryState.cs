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
        [SerializeField] private List<string> discoveredRegionIds = new List<string>();
        public event Action<string> RegionDiscovered;
        public IReadOnlyList<string> DiscoveredRegionIds => discoveredRegionIds;

        public void Configure(WorldRegionDefinition[] regions)
        {
            knownRegions = regions;
            if (discoveredRegionIds == null) discoveredRegionIds = new List<string>();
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

        public void Capture(GameSaveData data)
        {
            if (data != null) data.discoveredRegionIds = discoveredRegionIds.ToArray();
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