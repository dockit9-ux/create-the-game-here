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
    [Export(PropertyHint.Range, "15,180,1")] public float DoorSwingDegrees { get; set; } = 95f;
    [Export(PropertyHint.Range, "0.1,4,0.05")] public float DoorOpenDuration { get; set; } = 0.8f;
    [Export] public string BonusItemId { get; set; } = "";
    [Export] public int BonusItemQuantity { get; set; } = 0;
    [Export] public float HealingReward { get; set; } = 10f;
    [Export] public float EnergyReward { get; set; } = 15f;
    [Export] public string ShopkeeperRoleId { get; set; } = "blacksmith";
    [Export] public string ShopkeeperNameArabic { get; set; } = "حداد";
    [Export] public string ShopkeeperNameEnglish { get; set; } = "Blacksmith";
    private bool _interacting;
    private bool _doorOpening;

    public override void _Ready()
    {
        AddToGroup("interactables");
        if (Kind == InteractableKind.Chest && WorldPersistentState.Instance.IsCacheOpened(Identifier))
            SetDisabledState();
        else if (Kind == InteractableKind.LockedDoor && WorldPersistentState.Instance.IsDoorOpened(Identifier))
            ApplyOpenDoorState();
        else if (Kind == InteractableKind.Resource && WorldPersistentState.Instance.IsObjectDestroyed(Identifier))
            SetDisabledState();
        else if (Kind == InteractableKind.Bridge &&
                 WorldPersistentState.Instance.IsMechanismActivated(Identifier))
            Position += BridgeRaiseOffset;
    }

    public string GetPrompt()
    {
        bool english = !LocaleService.Instance.IsRtl;
        return Kind switch
        {
            InteractableKind.Shrine => english ? "Rest at shrine" : "استرح عند المزار",
            InteractableKind.Chest when WorldPersistentState.Instance.IsCacheOpened(Identifier) => "",
            InteractableKind.Chest => english ? "Open treasure cache" : "افتح صندوق الكنز",
            InteractableKind.Resource when WorldPersistentState.Instance.IsObjectDestroyed(Identifier) => "",
            InteractableKind.Resource => english ? "Gather resource" : "اجمع المورد",
            InteractableKind.Campfire => english ? "Rest at campfire" : "استرح عند موقد النار",
            InteractableKind.LockedDoor when WorldPersistentState.Instance.IsDoorOpened(Identifier) => "",
            InteractableKind.LockedDoor when InventoryService.Instance.Count(GameCatalog.NormalizeItemId(RequiredKeyItemId)) <= 0 =>
                english ? "Requires ancient key" : "يتطلب مفتاح الأطلال القديم",
            InteractableKind.LockedDoor => english ? "Open ancient door" : "افتح الباب القديم",
            InteractableKind.Lever when WorldPersistentState.Instance.IsMechanismActivated(Identifier) => "",
            InteractableKind.Lever => english ? "Activate mechanism" : "فعّل الآلية",
            InteractableKind.CraftingStation => english ? "Use crafting table" : "استخدم طاولة الصنع",
            InteractableKind.Shopkeeper => ShopPrompt(english),
            _ => ""
        };
    }

    private string ShopPrompt(bool english)
    {
        string role = ShopkeeperRoleId.ToLowerInvariant() switch
        {
            "herbalist" => english ? "Herbalist" : "العشّاب",
            "trader" => english ? "Trader" : "التاجر",
            _ => english ? "Blacksmith" : "الحداد"
        };
        string name = english ? ShopkeeperNameEnglish : ShopkeeperNameArabic;
        return english ? "Talk to " + name + " • " + role : "تحدث مع " + name + " • " + role;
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
        InventoryService inventory = InventoryService.Instance;
        string id = GameCatalog.NormalizeItemId(ItemId);
        int quantity = Math.Max(1, ItemQuantity);
        string bonusId = string.IsNullOrWhiteSpace(BonusItemId)
            ? "" : GameCatalog.NormalizeItemId(BonusItemId);
        int bonusQuantity = string.IsNullOrWhiteSpace(bonusId) ? 0 : Math.Max(1, BonusItemQuantity);

        // Validate both rewards first. If the second grant still fails, roll back the first.
        if (!inventory.CanAddItem(id, quantity)) return false;
        if (bonusQuantity > 0 && !inventory.CanAddItem(bonusId, bonusQuantity)) return false;
        if (!inventory.AddItem(id, quantity)) return false;
        if (bonusQuantity > 0 && !inventory.AddItem(bonusId, bonusQuantity))
        {
            inventory.RemoveItem(id, quantity);
            return false;
        }

        if (CurrencyReward > 0) inventory.AddCurrency(CurrencyReward);
        if (HealingReward > 0) GameState.Instance.Heal(HealingReward);
        if (EnergyReward > 0) GameState.Instance.RestoreEnergy(EnergyReward);
        WorldPersistentState.Instance.MarkCacheOpened(Identifier);
        WorldService.Instance.RecordTreasureOpened();
        SetDisabledState();
        SaveService.Instance.RequestAutosave();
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
        if (_doorOpening || WorldPersistentState.Instance.IsDoorOpened(Identifier)) return false;
        string key = GameCatalog.NormalizeItemId(RequiredKeyItemId);
        if (InventoryService.Instance.Count(key) <= 0) return false;

        // As in Unity AncientLockedDoorInteractable, the key is checked but not consumed.
        _doorOpening = true;
        Vector3 closedRotation = Rotation;
        Vector3 openRotation = new(
            closedRotation.X,
            closedRotation.Y + Mathf.DegToRad(DoorSwingDegrees),
            closedRotation.Z);
        Tween tween = CreateTween();
        tween.TweenProperty(this, "rotation", openRotation, Math.Max(0.1f, DoorOpenDuration))
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        tween.Finished += CompleteDoorOpening;
        return true;
    }

    private void CompleteDoorOpening()
    {
        _doorOpening = false;
        WorldPersistentState.Instance.MarkDoorOpened(Identifier);
        QuestService.Instance.AddProgressBySignal("world.ancient_door_opened");
        CollisionShape3D? collider = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
        if (collider is not null) collider.Disabled = true;
        SaveService.Instance.RequestAutosave();
    }

    private void ApplyOpenDoorState()
    {
        Rotation = new Vector3(
            Rotation.X,
            Rotation.Y + Mathf.DegToRad(DoorSwingDegrees),
            Rotation.Z);
        CollisionShape3D? collider = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
        if (collider is not null) collider.Disabled = true;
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
