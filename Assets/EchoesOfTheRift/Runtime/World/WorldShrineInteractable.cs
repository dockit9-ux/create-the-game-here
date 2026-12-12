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
            if (location == null || interactor == null) return false;
            WorldDiscoveryState state = ResolveDiscoveryState(interactor);
            if (state == null) return false;
            WorldRegionLoader loader = interactor.GetComponentInParent<WorldRegionLoader>();
            return loader == null || !loader.IsLoading;
        }

        public string GetPrompt(GameObject interactor)
        {
            if (location == null) return string.Empty;
            WorldDiscoveryState state = interactor != null ? ResolveDiscoveryState(interactor) : null;
            bool discovered = state != null && state.IsLocationDiscovered(location.LocationId);
            return discovered
                ? GameLocale.Text("افتح خريطة السفر السريع", "Open fast-travel map")
                : GameLocale.Text("اكتشف المزار القديم", "Discover ancient shrine");
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            WorldDiscoveryState state = ResolveDiscoveryState(interactor);
            if (state == null) return;
            state.MarkLocationDiscovered(location.LocationId);
            WorldMapController map = interactor.GetComponentInParent<WorldMapController>();
            map?.OpenMapForRegion(location.RegionId);
        }

        private WorldDiscoveryState ResolveDiscoveryState(GameObject interactor)
        {
            return discoveryState != null
                ? discoveryState
                : interactor != null
                    ? interactor.GetComponentInParent<WorldDiscoveryState>()
                    : null;
        }
    }
}