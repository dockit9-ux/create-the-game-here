using UnityEngine;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class WorldShrineInteractable : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private WorldMapLocationDefinition location;
        [SerializeField] private WorldDiscoveryState discoveryState;

        public void Configure(WorldMapLocationDefinition definition, WorldDiscoveryState discovery)
        {
            location = definition;
            discoveryState = discovery;
        }

        public bool CanInteract(GameObject interactor)
        {
            if (location == null || discoveryState == null || interactor == null) return false;
            WorldRegionLoader loader = interactor.GetComponentInParent<WorldRegionLoader>();
            return loader == null || !loader.IsLoading;
        }

        public string GetPrompt(GameObject interactor)
        {
            if (location == null) return string.Empty;
            bool discovered = discoveryState != null && discoveryState.IsLocationDiscovered(location.LocationId);
            return discovered
                ? GameLocale.Text("افتح خريطة السفر السريع", "Open fast-travel map")
                : GameLocale.Text("اكتشف المزار القديم", "Discover ancient shrine");
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            discoveryState.MarkLocationDiscovered(location.LocationId);
            WorldMapController map = interactor.GetComponentInParent<WorldMapController>();
            map?.OpenMapForRegion(location.RegionId);
        }
    }
}