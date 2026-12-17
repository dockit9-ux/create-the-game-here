using Godot;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Godot port of Unity ShopkeeperInteractable. It uses the original rigged
/// merchant scene and delegates pricing, stock, transactions and equipment
/// upgrades to the migrated ShopService.
/// </summary>
public partial class ShopkeeperInteractable : Area3D, IWorldInteractable
{
    [Export] public string MerchantId { get; set; } = "";
    [Export] public string RoleId { get; set; } = "blacksmith";
    [Export] public string NameArabic { get; set; } = "التاجر";
    [Export] public string NameEnglish { get; set; } = "Shopkeeper";

    private OriginalActorVisual? _visual;
    private bool _talking;

    public bool HasOriginalActorVisual => _visual?.IsLoaded == true;
    public bool HasCompleteShopAnimationLibrary => _visual is not null &&
        _visual.HasClip("Idle") && _visual.HasClip("Talk") &&
        _visual.HasClip("Trade") && _visual.HasClip("Present_Goods") &&
        _visual.HasClip("Restock");

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        AddToGroup("interactables");
        CollisionLayer = WorldInteractionLayers.Interactable;
        CollisionMask = 0;
    }

    public bool AttachOriginalVisual()
    {
        if (_visual is not null)
            return false;

        if (string.IsNullOrWhiteSpace(MerchantId) ||
            !World.ActorSceneCatalog.HasMerchant(MerchantId))
            return false;

        var visual = new OriginalActorVisual
        {
            Name = "OriginalMerchantVisual",
            Position = Vector3.Zero
        };
        AddChild(visual);
        if (!visual.LoadOriginalScene(World.ActorSceneCatalog.MerchantScenePath(MerchantId), .92f))
        {
            visual.QueueFree();
            return false;
        }

        visual.SetAlwaysProcess(true);
        visual.Play("Idle", restart: true);
        _visual = visual;
        return true;
    }

    public bool CanInteract(PlayerCharacter interactor) =>
        interactor is not null &&
        GodotObject.IsInstanceValid(interactor) &&
        interactor.IsInsideTree() &&
        !ShopService.Instance.IsOpen &&
        !CraftingService.Instance.IsOpen &&
        !GetTree().Paused &&
        HasOriginalActorVisual &&
        World.ActorSceneCatalog.HasMerchant(MerchantId);

    public string GetPrompt(PlayerCharacter interactor)
    {
        bool english = !EchoesOfTheRift.Core.LocaleService.Instance.IsRtl;
        string name = english ? NameEnglish : NameArabic;
        string role = RoleId.ToLowerInvariant() switch
        {
            "herbalist" => english ? "Herbalist" : "العشّاب",
            "trader" => english ? "Trader" : "التاجر",
            _ => english ? "Blacksmith" : "الحداد"
        };

        return english
            ? $"Trade with {name} • {role}"
            : $"تسوّق لدى {name} • {role}";
    }

    public bool Interact(PlayerCharacter interactor)
    {
        if (!CanInteract(interactor))
            return false;

        bool opened = ShopService.Instance.OpenShop(RoleId, NameArabic, NameEnglish);
        if (!opened)
            return false;

        _talking = true;
        _visual?.Play("Trade", restart: true);
        return true;
    }

    public override void _Process(double delta)
    {
        if (_talking && !ShopService.Instance.IsOpen)
        {
            _talking = false;
            _visual?.Play("Idle", restart: true);
        }
    }
}
