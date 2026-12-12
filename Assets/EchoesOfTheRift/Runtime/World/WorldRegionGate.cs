using UnityEngine;
using EchoesOfTheRift.Progression;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class WorldRegionGate : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private WorldRegionDefinition destination;
        [SerializeField] private string lockedPromptArabic = "هذه المنطقة لم تُفتح بعد";
        [SerializeField] private string openPromptArabic = "اعبر إلى المنطقة";

        public void Configure(WorldRegionDefinition region) { destination = region; }

        public bool CanInteract(GameObject interactor)
        {
            if (destination == null || interactor == null) return false;
            WorldRegionLoader loader = interactor.GetComponentInParent<WorldRegionLoader>();
            if (loader == null || loader.IsLoading) return false;
            PlayerProgression progression = interactor.GetComponentInParent<PlayerProgression>();
            int level = progression != null ? progression.Level : 1;
            return level >= destination.UnlockLevel;
        }

        public string GetPrompt(GameObject interactor)
        {
            if (destination == null) return string.Empty;
            PlayerProgression progression = interactor != null
                ? interactor.GetComponentInParent<PlayerProgression>() : null;
            int level = progression != null ? progression.Level : 1;
            return level >= destination.UnlockLevel
                ? openPromptArabic + ": " + destination.DisplayNameArabic
                : lockedPromptArabic + " • " + destination.UnlockLevel;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            interactor.GetComponentInParent<WorldRegionLoader>()?.LoadRegion(destination);
        }
    }
}