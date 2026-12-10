using UnityEngine;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class RegionDiscoveryTrigger : MonoBehaviour
    {
        [SerializeField] private string regionId = "VerdantReach";

        private void Reset()
        {
            Collider trigger = GetComponent<Collider>();
            if (trigger != null) trigger.isTrigger = true;
        }

        public void Configure(string id) { regionId = id; }

        private void OnTriggerEnter(Collider other)
        {
            other.GetComponentInParent<WorldDiscoveryState>()?.MarkDiscovered(regionId);
        }
    }
}