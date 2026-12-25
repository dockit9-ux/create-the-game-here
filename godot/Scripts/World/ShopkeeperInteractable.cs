using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Godot port of Unity ShopkeeperInteractable. It uses the original rigged
/// merchant scene and delegates pricing, stock, transactions and equipment
/// upgrades to the migrated ShopService.
/// </summary>
public partial class ShopkeeperInteractable : Area3D, IWorldInteractable, IRegionStreamable
{
    [Export] public string MerchantId { get; set; } = "";
    [Export] public string RoleId { get; set; } = "blacksmith";
    [Export] public string NameArabic { get; set; } = "التاجر";
    [Export] public string NameEnglish { get; set; } = "Shopkeeper";

    private OriginalActorVisual? _visual;
    private bool _talking;
    private uint _streamCollisionLayer;
    private uint _streamCollisionMask;

    public bool HasOriginalActorVisual => _visual?.IsLoaded == true;
    public bool IsAmbientRoutinePaused =>
        _talking || GetTree().Paused ||
        (ShopService.Instance is not null && GodotObject.IsInstanceValid(ShopService.Instance) && ShopService.Instance.IsOpen) ||
        (CraftingService.Instance is not null && GodotObject.IsInstanceValid(CraftingService.Instance) && CraftingService.Instance.IsOpen);
    public bool HasCompleteShopAnimationLibrary => _visual is not null &&
        _visual.HasClip("Idle") && _visual.HasClip("Walk") &&
        _visual.HasClip("Talk") && _visual.HasClip("Trade") &&
        _visual.HasClip("Present_Goods") && _visual.HasClip("Restock");

    public override void _Ready()
    {
        _streamCollisionLayer = WorldInteractionLayers.Interactable;
        _streamCollisionMask = 0;
        ProcessMode = ProcessModeEnum.Always;
        AddToGroup("interactables");
        AddToGroup("shopkeepers");
        CollisionLayer = _streamCollisionLayer;
        CollisionMask = _streamCollisionMask;
    }

    public Vector3 StreamWorldPosition => GlobalPosition;
    public bool KeepStreamActive => _talking || ShopService.Instance.IsOpen;

    public void SetStreamingState(bool visible, bool simulationEnabled)
    {
        if (KeepStreamActive)
        {
            visible = true;
            simulationEnabled = true;
        }

        Visible = visible;
        CollisionLayer = simulationEnabled ? _streamCollisionLayer : 0u;
        CollisionMask = simulationEnabled ? _streamCollisionMask : 0u;
        ProcessMode = simulationEnabled
            ? ProcessModeEnum.Always
            : ProcessModeEnum.Disabled;
        // Inherit the merchant state so distant AnimationPlayers stop ticking.
        _visual?.SetAlwaysProcess(_talking);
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

        int discount = RegionalVillageBenefits.GetTradeDiscountPercent(
            GameState.Instance.CurrentRegion);
        string favour = discount > 0
            ? (english ? $" • Protected village: {discount}% off" : $" • القرية محمية: خصم {discount}%")
            : "";
        return english
            ? $"Trade with {name} • {role}{favour}"
            : $"تسوّق لدى {name} • {role}{favour}";
    }

    public bool SetAmbientRoutineAnimation(string requestedClip)
    {
        if (IsAmbientRoutinePaused || _visual is null || !GodotObject.IsInstanceValid(_visual))
            return false;

        string clip = !string.IsNullOrWhiteSpace(requestedClip) && _visual.HasClip(requestedClip)
            ? requestedClip
            : "Idle";
        _visual.SetTalking(clip is "Talk" or "Trade" or "Present_Goods");
        return _visual.Play(clip);
    }

    public bool Interact(PlayerCharacter interactor)
    {
        if (!CanInteract(interactor))
            return false;

        bool opened = ShopService.Instance.OpenShop(RoleId, NameArabic, NameEnglish);
        if (!opened)
            return false;

        _talking = true;
        _visual?.SetAlwaysProcess(true);
        _visual?.SetTalking(true);
        _visual?.SetFacialExpression("Facial_Surprise", .72f);
        _visual?.Play("Trade", restart: true);
        return true;
    }

    public override void _Process(double delta)
    {
        if (_talking && !ShopService.Instance.IsOpen)
        {
            _talking = false;
            _visual?.SetTalking(false);
            _visual?.ClearFacialExpression();
            _visual?.Play("Idle", restart: true);
            _visual?.SetAlwaysProcess(false);
        }
    }
}
