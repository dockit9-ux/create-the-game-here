using UnityEngine;
using EchoesOfTheRift.Quests;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class WorldMapDiscoveryTrigger : MonoBehaviour
    {
        [SerializeField] private WorldMapLocationDefinition location;
        [SerializeField] private WorldDiscoveryState discoveryState;

        private void Reset()
        {
            Collider trigger = GetComponent<Collider>();
            if (trigger != null) trigger.isTrigger = true;
        }

        public void Configure(WorldMapLocationDefinition definition, WorldDiscoveryState discovery)
        {
            location = definition;
            discoveryState = discovery;
            Collider trigger = GetComponent<Collider>();
            if (trigger != null) trigger.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (location == null) return;
            WorldDiscoveryState state = discoveryState != null
                ? discoveryState
                : other.GetComponentInParent<WorldDiscoveryState>();
            if (state != null && state.MarkLocationDiscovered(location.LocationId))
            {
                QuestSignalBus.Publish("world.location_discovered", 1);
                QuestSignalBus.Publish("world.location_discovered." + location.LocationId, 1);
            }
        }
    }
}