using UnityEngine;

namespace EchoesOfTheRift.World
{
    public interface IWorldInteractable
    {
        bool CanInteract(GameObject interactor);
        string GetPrompt(GameObject interactor);
        void Interact(GameObject interactor);
    }
}
