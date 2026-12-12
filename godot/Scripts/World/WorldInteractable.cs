using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

public partial class WorldInteractable : StaticBody3D
{
    public enum InteractableKind { Shrine, Chest, Resource, Campfire }
    [Export] public InteractableKind Kind { get; set; } = InteractableKind.Shrine;
    [Export] public string Identifier { get; set; } = "";
    [Export] public string ItemId { get; set; } = "herb";
    [Export] public int ItemQuantity { get; set; } = 2;

    public override void _Ready() => AddToGroup("interactables");

    public void Interact(PlayerCharacter player)
    {
        string flag = "interacted_" + Identifier;
        switch (Kind)
        {
            case InteractableKind.Shrine:
                WorldService.Instance.ActivateShrine(Identifier);
                GameState.Instance.Heal(GameState.Instance.MaxHealth);
                GameState.Instance.RestoreEnergy(GameState.Instance.MaxEnergy);
                break;
            case InteractableKind.Chest:
                if (WorldService.Instance.PersistentFlags.GetValueOrDefault(flag)) return;
                if (InventoryService.Instance.AddItem("health_potion", 1) &&
                    InventoryService.Instance.AddItem("rift_shard", 1))
                {
                    WorldService.Instance.PersistentFlags[flag] = true;
                    InventoryService.Instance.AddCurrency(35);
                }
                break;
            case InteractableKind.Resource:
                if (InventoryService.Instance.AddItem(ItemId, ItemQuantity))
                    WorldService.Instance.PersistentFlags[flag] = true;
                break;
            case InteractableKind.Campfire:
                GameState.Instance.Heal(28);
                GameState.Instance.RestoreEnergy(22);
                GameState.Instance.Stamina = GameState.Instance.MaxStamina;
                break;
        }
        SaveService.Instance.RequestAutosave();
    }
}
