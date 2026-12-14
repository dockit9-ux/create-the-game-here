using EchoesOfTheRift.Actors;

namespace EchoesOfTheRift.World;

/// <summary>
/// Godot counterpart of the original Unity IWorldInteractable contract.
/// A prompt may remain visible while CanInteract is false (for example, a
/// locked door explains which key is required).
/// </summary>
public interface IWorldInteractable
{
    bool CanInteract(PlayerCharacter interactor);
    string GetPrompt(PlayerCharacter interactor);
    bool Interact(PlayerCharacter interactor);
}
