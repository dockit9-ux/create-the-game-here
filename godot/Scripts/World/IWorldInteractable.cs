using EchoesOfTheRift.Actors;

namespace EchoesOfTheRift.World;

/// <summary>
/// Dedicated layer for player interaction probes. Its objects use collision mask
/// zero, so they can be queried without becoming physical blockers for the hero.
/// </summary>
public static class WorldInteractionLayers
{
    public const uint Interactable = 1u << 19;
}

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
