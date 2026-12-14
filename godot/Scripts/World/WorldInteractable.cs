using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

public partial class WorldInteractable : StaticBody3D
{
    public enum InteractableKind { Shrine, Chest, Resource, Campfire, LockedDoor, Lever, Bridge, CraftingStation, Shopkeeper }

    [Export] public InteractableKind Kind { get; set; } = InteractableKind.Shrine;
    [Export] public string Identifier { get; set; } = "";
    [Export] public string ItemId { get; set; } = "item.healing_herb";
    [Export] public int ItemQuantity { get; set; } = 1;
    [Export] public int CurrencyReward { get; set; } = 0;
    [Export] public string RequiredKeyItemId { get; set; } = "item.ancient_key";
    [Export] public NodePath LinkedBridgePath { get; set; } = new();
    [Export] public Vector3 BridgeRaiseOffset { get; set; } = new(0, 4.5f, 0);
    [Export] public float DoorOpenOffset { get; set; } = 3.2f;
    [Export] public string ShopkeeperRoleId { get; set; } = "blacksmith";
    [Export] public string ShopkeeperNameArabic { get; set; } = "حداد";
    [Export] public string ShopkeeperNameEnglish { get; set; } = "Blacksmith";
    private bool _interacting;

    public override void _Ready()
    {
        AddToGroup("interactables");
        if (Kind == InteractableKind.Chest && WorldPersistentState.Instance.IsCacheOpened(Identifier))
            SetDisabledState();
        else if (Kind == InteractableKind.LockedDoor && WorldPersistentState.Instance.IsDoorOpened(Identifier))
            SetDisabledState();
        else if (Kind == InteractableKind.Resource && WorldPersistentState.Instance.IsObjectDestroyed(Identifier))
            SetDisabledState();
        else if (Kind == InteractableKind.Bridge &&
                 WorldPersistentState.Instance.IsMechanismActivated(Identifier))
            Position += BridgeRaiseOffset;
    }

    public bool Interact(PlayerCharacter player)
    {
        if (_interacting) return false;
        _interacting = true;
        bool result = Kind switch
        {
            InteractableKind.Shrine => UseShrine(),
            InteractableKind.Chest => OpenCache(),
            InteractableKind.Resource => GatherResource(),
            InteractableKind.Campfire => RestAtCampfire(),
            InteractableKind.LockedDoor => OpenLockedDoor(),
            InteractableKind.Lever => ActivateLever(),
            InteractableKind.Bridge => false,
            InteractableKind.CraftingStation => CraftingService.Instance.OpenStation(),
            InteractableKind.Shopkeeper => ShopService.Instance.OpenShop(
                ShopkeeperRoleId, ShopkeeperNameArabic, ShopkeeperNameEnglish),
            _ => false
        };
        _interacting = false;
        return result;
    }

    private bool UseShrine()
    {
        bool discovered = WorldService.Instance.ActivateShrine(Identifier);
        GameState.Instance.Heal(GameState.Instance.MaxHealth);
        GameState.Instance.RestoreEnergy(GameState.Instance.MaxEnergy);
        GameState.Instance.Stamina = GameState.Instance.MaxStamina;
        SaveService.Instance.RequestAutosave();
        return discovered;
    }

    private bool OpenCache()
    {
        if (WorldPersistentState.Instance.IsCacheOpened(Identifier)) return false;
        string id = GameCatalog.NormalizeItemId(ItemId);
        if (!InventoryService.Instance.CanAddItem(id, Math.Max(1, ItemQuantity))) return false;
        if (!InventoryService.Instance.AddItem(id, Math.Max(1, ItemQuantity))) return false;
        if (CurrencyReward > 0) InventoryService.Instance.AddCurrency(CurrencyReward);
        WorldPersistentState.Instance.MarkCacheOpened(Identifier);
        WorldService.Instance.RecordTreasureOpened();
        SetDisabledState();
        return true;
    }

    private bool GatherResource()
    {
        if (WorldPersistentState.Instance.IsObjectDestroyed(Identifier)) return false;
        string id = GameCatalog.NormalizeItemId(ItemId);
        if (!InventoryService.Instance.AddItem(id, Math.Max(1, ItemQuantity))) return false;
        WorldPersistentState.Instance.MarkObjectDestroyed(Identifier);
        WorldService.Instance.RecordResourceGathered(id, Math.Max(1, ItemQuantity));
        SetDisabledState();
        return true;
    }

    private bool RestAtCampfire()
    {
        GameState.Instance.Heal(GameState.Instance.MaxHealth);
        GameState.Instance.RestoreEnergy(GameState.Instance.MaxEnergy);
        GameState.Instance.Stamina = GameState.Instance.MaxStamina;
        SaveService.Instance.RequestAutosave();
        return true;
    }

    private bool OpenLockedDoor()
    {
        if (WorldPersistentState.Instance.IsDoorOpened(Identifier)) return false;
        string key = GameCatalog.NormalizeItemId(RequiredKeyItemId);
        if (InventoryService.Instance.Count(key) <= 0) return false;
        // The original Unity door checks the ancient key but preserves it as a key item.
        WorldPersistentState.Instance.MarkDoorOpened(Identifier);
        SetDisabledState();
        return true;
    }

    private bool ActivateLever()
    {
        if (WorldPersistentState.Instance.IsMechanismActivated(Identifier)) return false;
        WorldPersistentState.Instance.MarkMechanismActivated(Identifier);
        WorldService.Instance.RecordMechanismActivated();
        Node3D? bridge = string.IsNullOrEmpty(LinkedBridgePath.ToString())
            ? null
            : GetNodeOrNull<Node3D>(LinkedBridgePath);
        if (bridge is not null)
        {
            bridge.CreateTween()
                .TweenProperty(bridge, "position", bridge.Position + BridgeRaiseOffset, .85)
                .SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.Out);
        }
        return true;
    }

    private void SetDisabledState()
    {
        CollisionShape3D? collider = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
        if (collider is not null) collider.Disabled = true;
        foreach (Node node in GetChildren())
            if (node is MeshInstance3D mesh) mesh.Visible = false;
    }
}
