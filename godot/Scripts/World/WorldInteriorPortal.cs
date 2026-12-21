using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Walk-up portal between a regional exterior and its authored interior room.
/// The return location and active room ID are persisted with WorldObjectSnapshot.
/// </summary>
public partial class WorldInteriorPortal : StaticBody3D, IWorldInteractable
{
    [Export] public string InteriorId { get; set; } = "";
    [Export] public bool IsExitPortal { get; set; }

    public override void _Ready()
    {
        AddToGroup("interactables");
        CollisionLayer = 1;
        CollisionMask = 1;
    }

    public bool CanInteract(PlayerCharacter interactor)
    {
        if (!WorldInteriorCatalog.TryGet(InteriorId, out WorldInteriorDefinition definition) ||
            definition.RegionId != GameState.Instance.CurrentRegion)
            return false;

        WorldPersistentState state = WorldPersistentState.Instance;
        return IsExitPortal
            ? state.ActiveInteriorId == InteriorId
            : string.IsNullOrEmpty(state.ActiveInteriorId);
    }

    public string GetPrompt(PlayerCharacter interactor)
    {
        if (!WorldInteriorCatalog.TryGet(InteriorId, out WorldInteriorDefinition definition))
            return "";

        bool english = GameState.Instance.Language == "en";
        if (IsExitPortal)
            return english ? "Return to the exterior" : "العودة إلى العالم الخارجي";

        return english
            ? "Enter " + definition.NameEnglish
            : "ادخل " + definition.NameArabic;
    }

    public bool Interact(PlayerCharacter interactor)
    {
        if (!CanInteract(interactor) ||
            !WorldInteriorCatalog.TryGet(InteriorId, out WorldInteriorDefinition definition))
            return false;

        WorldPersistentState state = WorldPersistentState.Instance;
        if (!IsExitPortal)
        {
            if (!state.TryEnterInterior(InteriorId, definition.RegionId, interactor.GlobalPosition))
                return false;

            WorldService.Instance.DiscoverLocation(InteriorId);
            if (WorldDungeonCatalog.TryGetByInterior(InteriorId, out WorldDungeonDefinition dungeon))
            {
                if (!state.BeginDungeon(dungeon.Id) ||
                    !WorldDungeonCatalog.TryGetFloor(dungeon.Id, state.ActiveDungeonFloor, out WorldDungeonFloorDefinition floor))
                {
                    state.TryExitInterior(InteriorId, out _);
                    return false;
                }

                interactor.TeleportTo(floor.SpawnPosition);
                QuestService.Instance.AddProgressBySignal("world.dungeon.entered." + dungeon.Id);
                QuestService.Instance.AddProgressBySignal(
                    "world.dungeon.floor_reached." + dungeon.Id + "." + floor.Index);
            }
            else
            {
                interactor.TeleportTo(definition.SpawnPosition);
            }

            if (GetParent() is WorldBuilder entryWorldBuilder)
                entryWorldBuilder.SetActiveInteriorReflectionProbe(InteriorId);

            QuestService.Instance.AddProgressBySignal("world.interior.entered." + InteriorId);
            return true;
        }

        if (!state.TryExitInterior(InteriorId, out Vector3 returnPosition))
            return false;

        interactor.TeleportTo(returnPosition);
        if (GetParent() is WorldBuilder exitWorldBuilder)
            exitWorldBuilder.SetActiveInteriorReflectionProbe("");
        return true;
    }
}
