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
    private bool _navigationRoutineManaged;
    private string _ambientRoutineClip = "Idle";
    private uint _streamCollisionLayer;
    private uint _streamCollisionMask;

    public bool HasOriginalActorVisual => _visual?.IsLoaded == true;
    public bool HasFacialDialogueAnimations =>
        _visual is not null &&
        _visual.HasCompleteFacialPresentation &&
        _visual.HasClip("Talk");
    public string AmbientRoutineClip => _ambientRoutineClip;
    public bool HasActiveAmbientRoutineClip =>
        _visual is not null && _visual.HasClip(_ambientRoutineClip);
    public bool HasCompleteShopAnimationLibrary => _visual is not null &&
        _visual.HasClip("Idle") && _visual.HasClip("Talk") &&
        _visual.HasClip("Trade") && _visual.HasClip("Present_Goods") &&
        _visual.HasClip("Restock");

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
    public bool IsAmbientRoutinePaused =>
        _talking ||
        ShopService.Instance.IsOpen ||
        CraftingService.Instance.IsOpen ||
        GetTree().Paused ||
        !IsActiveRegion;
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
        _visual?.SetAlwaysProcess(false);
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
        _visual = visual;
        SetAmbientRoutineClip("Idle", restart: true);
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

    public bool Interact(PlayerCharacter interactor)
    {
        if (!CanInteract(interactor))
            return false;

        bool opened = ShopService.Instance.OpenShop(RoleId, NameArabic, NameEnglish);
        if (!opened)
            return false;

        _talking = true;
        SetAmbientRoutineClip("Trade", restart: true);
        return true;
    }

    private bool IsActiveRegion
    {
        get
        {
            if (GetParent() is not WorldBuilder builder ||
                WorldService.Instance is null ||
                !GodotObject.IsInstanceValid(WorldService.Instance))
                return true;

            return GameCatalog.NormalizeRegionId(builder.ActiveRegionId) ==
                GameCatalog.NormalizeRegionId(WorldService.Instance.CurrentRegion.Id);
        }
    }

    public bool SetAmbientRoutineAnimation(string requestedClip)
    {
        if (IsAmbientRoutinePaused || _visual is null ||
            !GodotObject.IsInstanceValid(_visual) || !_visual.IsLoaded)
            return false;

        string clip = !string.IsNullOrWhiteSpace(requestedClip) && _visual.HasClip(requestedClip)
            ? requestedClip
            : "Idle";
        if (!_visual.HasClip(clip))
            return false;

        _visual.SetTalking(clip is "Talk" or "Trade" or "Present_Goods");
        SetAmbientRoutineClip(clip);
        return true;
    }

    public void SetNavigationRoutineManaged(bool managed) =>
        _navigationRoutineManaged = managed;

    private void SetAmbientRoutineClip(string clip, bool restart = false)
    {
        if (_visual is null || !GodotObject.IsInstanceValid(_visual) ||
            !_visual.IsLoaded || !_visual.HasClip(clip))
            return;

        if (!restart && string.Equals(
                _ambientRoutineClip, clip, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(_visual.CurrentClip, clip, StringComparison.OrdinalIgnoreCase))
            return;

        _ambientRoutineClip = clip;
        _visual.SetTalking(clip is "Talk" or "Trade" or "Present_Goods");
        _visual.Play(clip, restart);
    }

    private string ResolveDailyRoutineClip(float hour)
    {
        if (!float.IsFinite(hour))
            hour = 9f;
        hour = ((hour % 24f) + 24f) % 24f;
        if (hour >= 20f || hour < 6f)
            return "Idle";

        return RoleId.Trim().ToLowerInvariant() switch
        {
            "blacksmith" => hour < 8f ? "Restock" :
                hour < 12f ? "Work" :
                hour < 14f ? "Present_Goods" :
                hour < 17f ? "Work" : "Present_Goods",
            "herbalist" => hour < 8f ? "Restock" :
                hour < 12f ? "Work" :
                hour < 15f ? "Present_Goods" :
                hour < 18f ? "Restock" : "Idle",
            "trader" => hour < 9f ? "Present_Goods" :
                hour < 12f ? "Idle" :
                hour < 15f ? "Restock" : "Present_Goods",
            _ => hour < 8f ? "Restock" :
                hour < 12f ? "Work" :
                hour < 16f ? "Present_Goods" : "Idle"
        };
    }

    public override void _Process(double delta)
    {
        if (_talking)
        {
            if (ShopService.Instance.IsOpen)
            {
                SetAmbientRoutineClip("Trade");
                return;
            }

            _talking = false;
            SetAmbientRoutineClip("Idle", restart: true);
            return;
        }

        if (_navigationRoutineManaged ||
            GetTree().Paused || delta <= 0 || !IsActiveRegion ||
            _visual is null || !GodotObject.IsInstanceValid(_visual) || !_visual.IsLoaded)
            return;

        float hour = WorldService.Instance is not null &&
            GodotObject.IsInstanceValid(WorldService.Instance)
            ? WorldService.Instance.WorldTimeHours
            : 9f;
        SetAmbientRoutineClip(ResolveDailyRoutineClip(hour));
    }

    public override void _ExitTree()
    {
        _talking = false;
        _visual?.Stop();
        _visual?.ReleaseForSceneTeardown();
        _visual = null;
    }
}
