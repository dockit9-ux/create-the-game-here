using UnityEngine;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.Crafting
{
    [DisallowMultipleComponent]
    public sealed class CraftingStationInteractable : MonoBehaviour, EchoesOfTheRift.World.IWorldInteractable
    {
        public bool CanInteract(GameObject interactor)
        {
            PlayerCraftingController crafting = interactor != null
                ? interactor.GetComponentInParent<PlayerCraftingController>() : null;
            return crafting != null && !crafting.IsOpen;
        }

        public string GetPrompt(GameObject interactor)
        {
            return GameLocale.Text("استخدم طاولة الصنع", "Use crafting table");
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            interactor.GetComponentInParent<PlayerCraftingController>()?.OpenStation();
        }
    }
}