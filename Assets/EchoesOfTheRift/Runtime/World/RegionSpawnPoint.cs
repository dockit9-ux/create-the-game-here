using UnityEngine;
namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class RegionSpawnPoint : MonoBehaviour
    {
        [SerializeField] private string regionId = "VerdantReach";
        public string RegionId => regionId;
        public void Configure(string id) { regionId = id; }
    }
}