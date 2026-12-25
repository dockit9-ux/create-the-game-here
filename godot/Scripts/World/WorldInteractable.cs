using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Actors;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

public partial class WorldInteractable : StaticBody3D, IWorldInteractable
{
    public enum InteractableKind { Shrine, Chest, Resource, Campfire, LockedDoor, Lever, Bridge, CraftingStation, Shopkeeper, RegionGate, InteriorEntrance, InteriorExit, RunePedestal }

    [Export] public InteractableKind Kind { get; set; } = InteractableKind.Shrine;
    [Export] public string Identifier { get; set; } = "";
    [Export] public string ItemId { get; set; } = "";
    [Export] public int ItemQuantity { get; set; } = 1;
    [Export] public int CurrencyReward { get; set; } = 18;
    [Export] public bool StartsOpened { get; set; }
    [Export] public string RequiredKeyItemId { get; set; } = "item.ancient_key";
    [Export] public string DestinationRegionId { get; set; } = "ember_scar";
    [Export] public Vector3 TeleportDestination { get; set; } = Vector3.Zero;
    [Export] public NodePath LinkedBridgePath { get; set; } = new();
    [Export] public Vector3 BridgeRaiseOffset { get; set; } = new(0, 4.5f, 0);
    [Export] public float DoorOpenOffset { get; set; } = 3.2f;
    [Export(PropertyHint.Range, "30,180,1")] public float DoorSwingDegrees { get; set; } = 94f;
    [Export(PropertyHint.Range, "0.1,4,0.05")] public float DoorOpenDuration { get; set; } = 1.1f;
    [Export] public string BonusItemId { get; set; } = "";
    [Export] public int BonusItemQuantity { get; set; } = 0;
    [Export] public float HealingReward { get; set; } = 10f;
    [Export] public float EnergyReward { get; set; } = 15f;
    [Export] public float CampfireHealthRestore { get; set; } = 45f;
    [Export] public float CampfireEnergyRestore { get; set; } = 50f;
    [Export] public float CampfireStaminaRestore { get; set; } = 50f;
    [Export] public float ResourceRespawnSeconds { get; set; } = 150f;
    [Export] public string ResourceNameArabic { get; set; } = "مورد";
    [Export] public string ResourceNameEnglish { get; set; } = "Resource";
    [Export] public string AdditionalQuestSignalId { get; set; } = "";
    [Export] public bool PersistentWorldDrop { get; set; } = true;
    [Export(PropertyHint.Range, "0.1,5,0.1")] public float LeverMovementDuration { get; set; } = 1.6f;
    [Export] public string ShopkeeperRoleId { get; set; } = "blacksmith";
    [Export] public string ShopkeeperNameArabic { get; set; } = "حداد";
    [Export] public string ShopkeeperNameEnglish { get; set; } = "Blacksmith";
    [Export] public string RunePuzzleId { get; set; } = "";
    [Export] public int RuneSequenceIndex { get; set; }
    [Export] public int RuneSequenceLength { get; set; }
    [Export] public string RequiredRunePuzzleId { get; set; } = "";
    [Export] public int RequiredRuneCount { get; set; }
    private bool _interacting;
    private bool _cacheOpened;
    private bool _doorOpening;
    private bool _leverMoving;
    private bool _resourceDepleted;
    private double _resourceRespawnRemaining;

    private WorldRegionLoader? RegionLoader =>
        IsInsideTree()
            ? GetTree().GetFirstNodeInGroup("world_region_loaders") as WorldRegionLoader
            : null;

    private bool RegionTransitionInProgress => RegionLoader?.IsLoading ?? false;

    public event Action? CacheOpened;

    public override void _Ready()
    {
        CollisionLayer = WorldInteractionLayers.Interactable;
        CollisionMask = 0;
        AddToGroup("interactables");
        if (Kind == InteractableKind.Chest)
        {
            _cacheOpened = StartsOpened ||
                WorldPersistentState.Instance.IsCacheOpened(Identifier);
            if (_cacheOpened)
                SetDisabledState();
        }
        else if (Kind == InteractableKind.LockedDoor && WorldPersistentState.Instance.IsDoorOpened(Identifier))
            ApplyOpenDoorState();
        else if (Kind == InteractableKind.Resource && PersistentWorldDrop &&
                 !string.IsNullOrWhiteSpace(Identifier) &&
                 WorldPersistentState.Instance.IsWorldDropCollected(Identifier))
        {
            _resourceDepleted = true;
            SetResourceVisible(false);
        }
        else if (Kind == InteractableKind.Lever &&
                 WorldPersistentState.Instance.IsMechanismActivated(Identifier))
        {
            // Unity AncientLeverInteractable restores the separately-linked bridge
            // when the mechanism flag exists in the world save.
            Node3D? bridge = Kind == InteractableKind.Lever
                ? ResolveLinkedBridge()
                : this;
            if (bridge is not null)
                bridge.Position += BridgeRaiseOffset;
            _leverMoving = false;
        }
        else if (Kind == InteractableKind.RunePedestal &&
                 WorldPersistentState.Instance.IsMechanismActivated(Identifier))
        {
            ApplyRunePedestalState();
        }
    }

    public override void _Process(double delta)
    {
        if (Kind != InteractableKind.Resource || !_resourceDepleted ||
            (PersistentWorldDrop && !string.IsNullOrWhiteSpace(Identifier)))
            return;

        _resourceRespawnRemaining = Math.Max(0, _resourceRespawnRemaining - delta);
        if (_resourceRespawnRemaining <= 0)
        {
            _resourceDepleted = false;
            SetResourceVisible(true);
        }
    }

    public bool CanInteract(PlayerCharacter interactor)
    {
        return Kind switch
        {
            InteractableKind.Shrine => !RegionTransitionInProgress &&
                GameCatalog.MapLocations.Any(location =>
                    location.Id == Identifier && location.Kind == MapLocationKind.Shrine),
            InteractableKind.Chest => !_cacheOpened && AreRequiredRunesCompleted() && CanAcceptChestRewards(),
            InteractableKind.RunePedestal => !WorldPersistentState.Instance.IsMechanismActivated(Identifier) &&
                RuneSequenceLength >= 2 && GetRuneSequenceProgress(RunePuzzleId, RuneSequenceLength) < RuneSequenceLength,
            InteractableKind.Resource => CanAcceptResource(),
            InteractableKind.Campfire => NeedsCampfireRest(),
            InteractableKind.LockedDoor => !_doorOpening &&
                !WorldPersistentState.Instance.IsDoorOpened(Identifier) &&
                InventoryService.Instance.Count(GameCatalog.NormalizeItemId(RequiredKeyItemId)) > 0,
            InteractableKind.Lever => !_leverMoving &&
                !WorldPersistentState.Instance.IsMechanismActivated(Identifier) &&
                ResolveLinkedBridge() is not null,
            InteractableKind.RegionGate => RegionLoader is not null &&
                !RegionTransitionInProgress && CanEnterRegion(),
            InteractableKind.InteriorEntrance or InteractableKind.InteriorExit =>
                IsValidInteriorDestination(),
            InteractableKind.CraftingStation => !CraftingService.Instance.IsOpen &&
                !ShopService.Instance.IsOpen,
            InteractableKind.Shopkeeper => !ShopService.Instance.IsOpen &&
                !CraftingService.Instance.IsOpen,
            _ => false
        };
    }

    public string GetPrompt(PlayerCharacter interactor) => GetPrompt();

    public string GetPrompt()
    {
        bool english = !LocaleService.Instance.IsRtl;
        return Kind switch
        {
            InteractableKind.Shrine when WorldService.Instance.DiscoveredLocations.Contains(Identifier) =>
                english ? "Open fast-travel map" : "افتح خريطة السفر السريع",
            InteractableKind.Shrine => english ? "Discover ancient shrine" : "اكتشف المزار القديم",
            InteractableKind.Chest when _cacheOpened => "",
            InteractableKind.Chest when !AreRequiredRunesCompleted() =>
                english ? "Relic sealed — activate every rune" : "الأثر مختوم — فعّل جميع الرموز",
            InteractableKind.Chest when !CanAcceptChestRewards() =>
                english ? "Inventory full — make room first" : "الحقيبة ممتلئة — أفرغ مساحة أولاً",
            InteractableKind.Chest => english ? "Open treasure cache" : "افتح الصندوق",
            InteractableKind.Resource when _resourceDepleted => english ? "Resource is regrowing..." : "المورد ينمو من جديد...",
            InteractableKind.Resource when !CanAcceptResource() => english ? "Inventory is full" : "الحقيبة ممتلئة",
            InteractableKind.Resource => english
                ? "Gather: " + ResourceNameEnglish
                : "اجمع: " + ResourceNameArabic,
            InteractableKind.Campfire => GetCampfirePrompt(english),
            InteractableKind.LockedDoor when WorldPersistentState.Instance.IsDoorOpened(Identifier) => "",
            InteractableKind.LockedDoor when InventoryService.Instance.Count(GameCatalog.NormalizeItemId(RequiredKeyItemId)) <= 0 =>
                english ? "Sealed door — requires the Ancient Ruins Key" : "باب مختوم — يحتاج مفتاح الأطلال",
            InteractableKind.LockedDoor => english ? "Use the Ancient Key to open the door" : "استخدم مفتاح الأطلال لفتح الباب",
            InteractableKind.Lever when _leverMoving || WorldPersistentState.Instance.IsMechanismActivated(Identifier) => "",
            InteractableKind.Lever => english ? "Activate mechanism" : "فعّل الآلية",
            InteractableKind.RegionGate => GetRegionGatePrompt(english),
            InteractableKind.InteriorEntrance => GetInteriorEntrancePrompt(english),
            InteractableKind.InteriorExit => english ? "Return to the surface" : "عد إلى السطح",
            InteractableKind.RunePedestal when WorldPersistentState.Instance.IsMechanismActivated(Identifier) => "",
            InteractableKind.RunePedestal => GetRunePrompt(english),
            InteractableKind.CraftingStation => english ? "Use crafting table" : "استخدم طاولة الصنع",
            InteractableKind.Shopkeeper => ShopPrompt(english),
            _ => ""
        };
    }

    private bool NeedsCampfireRest() =>
        GameState.Instance.Health < GameState.Instance.MaxHealth ||
        GameState.Instance.Energy < GameState.Instance.MaxEnergy ||
        GameState.Instance.Stamina < GameState.Instance.MaxStamina;

    private string GetCampfirePrompt(bool english)
    {
        bool needsRest = NeedsCampfireRest();
        return needsRest
            ? (english ? "Rest at the campfire to recover" : "استرح عند النار واستعد عافيتك")
            : (english ? "You are fully rested" : "أنت بكامل عافيتك");
    }

    private bool CanAcceptResource()
    {
        if (_resourceDepleted || string.IsNullOrWhiteSpace(ItemId)) return false;
        return InventoryService.Instance.CanAddItem(
            GameCatalog.NormalizeItemId(ItemId), Math.Max(1, ItemQuantity));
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
            InteractableKind.Shrine => UseShrine(player),
            InteractableKind.Chest => OpenCache(),
            InteractableKind.Resource => GatherResource(),
            InteractableKind.Campfire => RestAtCampfire(),
            InteractableKind.LockedDoor => OpenLockedDoor(),
            InteractableKind.Lever => ActivateLever(),
            InteractableKind.RegionGate => EnterRegion(player),
            InteractableKind.InteriorEntrance or InteractableKind.InteriorExit =>
                UseInteriorPortal(player),
            InteractableKind.RunePedestal => ActivateRunePedestal(),
            InteractableKind.Bridge => false,
            InteractableKind.CraftingStation => CraftingService.Instance.OpenStation(),
            InteractableKind.Shopkeeper => ShopService.Instance.OpenShop(
                ShopkeeperRoleId, ShopkeeperNameArabic, ShopkeeperNameEnglish),
            _ => false
        };
        _interacting = false;
        if (result)
        {
            string cue = Kind switch
            {
                InteractableKind.Chest => "chest_open",
                InteractableKind.Shrine => "discovery",
                InteractableKind.Shopkeeper or InteractableKind.CraftingStation => "ui_confirm",
                InteractableKind.RegionGate or InteractableKind.InteriorEntrance or
                    InteractableKind.InteriorExit => "discovery",
                _ => "ui_confirm"
            };
            // Runtime interactables are in the scene tree; source-parity tests may
            // invoke them before attachment. Use local Position in that test-only case
            // rather than asking Godot for a global transform on an orphaned Node3D.
            Vector3 cueOrigin = IsInsideTree() ? GlobalPosition : Position;
            AudioManager.Instance.PlaySpatialCue(
                cue, cueOrigin + Vector3.Up * .9f,
                Kind == InteractableKind.Chest ? 1f : .62f,
                maxDistance: Kind is InteractableKind.RegionGate or
                    InteractableKind.InteriorEntrance or InteractableKind.InteriorExit ? 64f : 34f);
        }
        return result;
    }

    /// <summary>Unity WorldRegionGate.Configure equivalent.</summary>
    public void Configure(RegionDefinition destination) =>
        ConfigureRegionGate(destination);

    /// <summary>Unity WorldShrineInteractable.Configure equivalent.</summary>
    public void Configure(MapLocationDefinition location) =>
        ConfigureShrine(location);

    /// <summary>Unity WorldRegionGate.Configure equivalent.</summary>
    public void ConfigureRegionGate(RegionDefinition destination) =>
        DestinationRegionId = destination?.Id ?? "";

    /// <summary>Unity WorldShrineInteractable.Configure equivalent.</summary>
    public void ConfigureShrine(MapLocationDefinition location) =>
        Identifier = location?.Id ?? "";

    /// <summary>Unity TreasureCache.Configure equivalent using the Godot catalogue IDs.</summary>
    public void ConfigureTreasureCache(
        string stableId,
        string? rewardItemId,
        int rewardItemCount,
        int currencyReward,
        string? bonusItemId = null,
        int bonusItemCount = 0,
        bool startsOpened = false)
    {
        Identifier = stableId?.Trim() ?? "";
        ItemId = rewardItemId ?? "";
        ItemQuantity = Math.Max(0, rewardItemCount);
        CurrencyReward = Math.Max(0, currencyReward);
        BonusItemId = bonusItemId ?? "";
        BonusItemQuantity = Math.Max(0, bonusItemCount);
        StartsOpened = startsOpened;
        _cacheOpened = StartsOpened ||
            (WorldPersistentState.Instance is not null &&
             GodotObject.IsInstanceValid(WorldPersistentState.Instance) &&
             WorldPersistentState.Instance.IsCacheOpened(Identifier));
        if (_cacheOpened && IsInsideTree())
            SetDisabledState();
    }

    /// <summary>Configure one stable step in a persisted, ordered interior rune sequence.</summary>
    public void ConfigureRunePedestal(string puzzleId, int sequenceIndex, int sequenceLength)
    {
        RunePuzzleId = puzzleId?.Trim() ?? "";
        RuneSequenceLength = Math.Clamp(sequenceLength, 2, 4);
        RuneSequenceIndex = Math.Clamp(sequenceIndex, 0, RuneSequenceLength - 1);
        Identifier = BuildRuneMechanismId(RunePuzzleId, RuneSequenceIndex);
    }

    /// <summary>Unity ResourceNodeInteractable.Configure equivalent.</summary>
    public void ConfigureResource(
        string itemId,
        string arabicName,
        string englishName,
        int quantity,
        float respawnSeconds = 150f,
        string? stableId = null,
        string? objectiveSignalId = null)
    {
        ItemId = itemId ?? "";
        ResourceNameArabic = arabicName ?? "مورد";
        ResourceNameEnglish = englishName ?? "Resource";
        ItemQuantity = Math.Max(1, quantity);
        ResourceRespawnSeconds = float.IsFinite(respawnSeconds)
            ? Math.Max(1f, respawnSeconds)
            : 150f;
        PersistentWorldDrop = !string.IsNullOrWhiteSpace(stableId);
        if (!string.IsNullOrWhiteSpace(stableId))
            Identifier = stableId.Trim();
        AdditionalQuestSignalId = objectiveSignalId?.Trim() ?? "";
    }

    /// <summary>Unity AncientLockedDoorInteractable.ConfigurePersistentState equivalent.</summary>
    public void ConfigurePersistentDoor(string stableId, string keyItemId = "item.ancient_key")
    {
        Identifier = stableId?.Trim() ?? "";
        RequiredKeyItemId = GameCatalog.NormalizeItemId(keyItemId);
    }

    /// <summary>Unity AncientLeverInteractable.Configure equivalent.</summary>
    public void ConfigureLever(
        Node3D bridge,
        Vector3 raiseOffset,
        string stableId,
        float movementDuration = 1.6f)
    {
        if (bridge is not null && GodotObject.IsInstanceValid(bridge))
            LinkedBridgePath = GetPathTo(bridge);
        BridgeRaiseOffset = raiseOffset;
        Identifier = stableId?.Trim() ?? "";
        LeverMovementDuration = float.IsFinite(movementDuration)
            ? Math.Max(.1f, movementDuration)
            : 1.6f;
    }

    /// <summary>Unity CampfireRestInteractable serialized reward setup equivalent.</summary>
    public void ConfigureCampfire(float health, float energy, float stamina)
    {
        CampfireHealthRestore = float.IsFinite(health) ? Math.Max(0f, health) : 45f;
        CampfireEnergyRestore = float.IsFinite(energy) ? Math.Max(0f, energy) : 50f;
        CampfireStaminaRestore = float.IsFinite(stamina) ? Math.Max(0f, stamina) : 50f;
    }

    private RegionDefinition? ResolveDestinationRegion() =>
        GameCatalog.Regions.FirstOrDefault(region =>
            region.Id == GameCatalog.NormalizeRegionId(DestinationRegionId));

    private bool CanEnterRegion()
    {
        RegionDefinition? region = ResolveDestinationRegion();
        return region is not null &&
            WorldService.Instance.CanEnterRegion(region.Id);
    }

    private bool IsValidInteriorDestination() =>
        float.IsFinite(TeleportDestination.X) &&
        float.IsFinite(TeleportDestination.Y) &&
        float.IsFinite(TeleportDestination.Z) &&
        (Kind == InteractableKind.InteriorExit ||
         GameCatalog.MapLocations.Any(location =>
             location.Id == Identifier &&
             location.Kind is MapLocationKind.Cave or MapLocationKind.Dungeon or MapLocationKind.Secret));

    private string GetInteriorEntrancePrompt(bool english)
    {
        MapLocationDefinition? location = GameCatalog.MapLocations.FirstOrDefault(item =>
            item.Id == Identifier);
        if (location is null)
            return english ? "Enter the hidden interior" : "ادخل الموقع المخفي";

        string name = english ? location.NameEn : location.NameAr;
        return english ? "Enter " + name : "ادخل " + name;
    }

    private bool UseInteriorPortal(PlayerCharacter player)
    {
        if (!IsValidInteriorDestination() || player is null ||
            !GodotObject.IsInstanceValid(player))
            return false;

        if (Kind == InteractableKind.InteriorEntrance)
            WorldService.Instance.DiscoverLocation(Identifier);

        // TeleportTo stores the exact transform in GameState and requests an
        // offline autosave; deterministic interior origins therefore survive a
        // close/relaunch without an extra, fragile save-schema field.
        player.TeleportTo(TeleportDestination);
        return true;
    }

    private string GetRegionGatePrompt(bool english)
    {
        RegionDefinition? region = ResolveDestinationRegion();
        if (region is null)
            return english ? "Unknown destination" : "وجهة غير معروفة";

        if (GameState.Instance.Level < region.UnlockLevel)
            return english
                ? $"Region locked — requires level {region.UnlockLevel}"
                : $"المنطقة مغلقة — تتطلب المستوى {region.UnlockLevel}";

        if (!WorldService.Instance.HasOriginalEnvironment(region.Id))
            return english
                ? "Original region environment is not available yet"
                : "ملفات البيئة الأصلية لهذه المنطقة غير متوفرة بعد";

        if (!WorldService.Instance.DiscoveredRegions.Contains(region.Id) &&
            RegionGateCatalog.TryGetForDestination(
                region.Id, out RegionGateDefinition? gate) &&
            gate is not null)
        {
            if (!WorldService.Instance.CompletedBosses.Contains(gate.RequiredBossId))
            {
                BossDefinition? requiredBoss = GameCatalog.Bosses.FirstOrDefault(boss =>
                    boss.Id == gate.RequiredBossId);
                string bossName = requiredBoss is null
                    ? gate.RequiredBossId
                    : english ? requiredBoss.NameEn : requiredBoss.NameAr;
                return english
                    ? $"The pass is sealed — defeat {bossName} first"
                    : $"الممر مختوم — اهزم {bossName} أولاً";
            }

            if (NarrativeChoiceCatalog.TryGet(
                gate.RequiredChoiceId, out NarrativeChoiceDefinition? choice) &&
                choice is not null)
            {
                if (!QuestService.Instance.CompletedQuests.Contains(choice.UnlockQuestId) &&
                    GameCatalog.Quests.TryGetValue(
                        choice.UnlockQuestId, out QuestDefinition? requiredQuest) &&
                    requiredQuest is not null)
                {
                    string questName = english ? requiredQuest.NameEn : requiredQuest.NameAr;
                    return english
                        ? $"Complete the main quest first: {questName}"
                        : $"أكمل المهمة الرئيسية أولاً: {questName}";
                }

                if (!QuestService.Instance.StoryChoices.ContainsKey(gate.RequiredChoiceId))
                {
                    string choiceName = english ? choice.NameEn : choice.NameAr;
                    return english
                        ? $"Speak with the regional guide and decide: {choiceName}"
                        : $"تحدث مع دليل المنطقة وسجّل قرارك: {choiceName}";
                }
            }
        }

        return LocaleService.Instance.IsRtl
            ? "اعبر إلى " + region.NameAr
            : "Enter " + region.NameEn;
    }

    private bool EnterRegion(PlayerCharacter player)
    {
        RegionDefinition? region = ResolveDestinationRegion();
        // WorldRegionLoader owns the asynchronous handoff and only moves the
        // player after the authored destination scene has passed readiness checks.
        // Never teleport into the outgoing region while its replacement is loading.
        return region is not null &&
            RegionLoader is not null &&
            !RegionTransitionInProgress &&
            CanEnterRegion() &&
            WorldService.Instance.EnterRegion(region.Id);
    }

    private bool UseShrine(PlayerCharacter player)
    {
        MapLocationDefinition? location = GameCatalog.MapLocations
            .FirstOrDefault(item => item.Id == Identifier &&
                item.Kind == MapLocationKind.Shrine);
        if (location is null) return false;

        // Match Unity WorldShrineInteractable: discover the location and open
        // the regional map. Restoring health/energy belongs to campfires.
        WorldService.Instance.ActivateShrine(Identifier);
        WorldService.Instance.RequestMapOpen(location.RegionId);
        return true;
    }

    private static string BuildRuneMechanismId(string puzzleId, int sequenceIndex) =>
        $"{puzzleId.Trim()}.step.{Math.Max(0, sequenceIndex)}";

    /// <summary>Returns the first unactivated step in a stable, contiguous rune sequence.</summary>
    public static int GetRuneSequenceProgress(
        IEnumerable<string>? activatedMechanisms,
        string puzzleId,
        int runeCount)
    {
        if (string.IsNullOrWhiteSpace(puzzleId) || runeCount <= 0 || activatedMechanisms is null)
            return 0;

        HashSet<string> activated = activatedMechanisms as HashSet<string> ??
            activatedMechanisms.ToHashSet(StringComparer.Ordinal);
        int progress = 0;
        while (progress < runeCount &&
               activated.Contains(BuildRuneMechanismId(puzzleId, progress)))
            progress++;
        return progress;
    }

    private int GetRuneSequenceProgress(string puzzleId, int runeCount) =>
        GetRuneSequenceProgress(
            WorldPersistentState.Instance.ActivatedMechanismIds,
            puzzleId,
            runeCount);

    private bool AreRequiredRunesCompleted() =>
        string.IsNullOrWhiteSpace(RequiredRunePuzzleId) || RequiredRuneCount <= 0 ||
        GetRuneSequenceProgress(RequiredRunePuzzleId, RequiredRuneCount) >= RequiredRuneCount;

    private string GetRunePrompt(bool english)
    {
        int progress = GetRuneSequenceProgress(RunePuzzleId, RuneSequenceLength);
        if (RuneSequenceIndex != progress)
            return english
                ? "This rune is dormant — activate the previous rune first"
                : "هذا الرمز خامل — فعّل الرمز السابق أولاً";

        return english
            ? $"Activate ancient rune {RuneSequenceIndex + 1}/{RuneSequenceLength}"
            : $"فعّل الرمز القديم {RuneSequenceIndex + 1}/{RuneSequenceLength}";
    }

    private bool ActivateRunePedestal()
    {
        if (string.IsNullOrWhiteSpace(RunePuzzleId) || RuneSequenceLength < 2 ||
            WorldPersistentState.Instance.IsMechanismActivated(Identifier))
            return false;

        int progress = GetRuneSequenceProgress(RunePuzzleId, RuneSequenceLength);
        if (RuneSequenceIndex != progress)
        {
            if (IsInsideTree() && AudioManager.Instance is not null &&
                GodotObject.IsInstanceValid(AudioManager.Instance))
                AudioManager.Instance.PlaySpatialCue(
                    "boss_telegraph", GlobalPosition + Vector3.Up, .45f, maxDistance: 22f);
            return false;
        }

        if (!WorldPersistentState.Instance.MarkMechanismActivated(Identifier))
            return false;

        ApplyRunePedestalState();
        WorldService.Instance.RecordMechanismActivated();
        QuestSignalBus.Publish("world.rune_sequence_step", 1);
        if (GetRuneSequenceProgress(RunePuzzleId, RuneSequenceLength) >= RuneSequenceLength)
            QuestSignalBus.Publish("world.rune_sequence_completed", 1);

        if (!SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot))
            GD.PushWarning($"Rune sequence '{RunePuzzleId}' advanced, but the checkpoint could not be written.");
        return true;
    }

    private void ApplyRunePedestalState()
    {
        CollisionShape3D? interactionShape = GetNodeOrNull<CollisionShape3D>("RuneInteractionShape");
        if (interactionShape is not null)
            interactionShape.Disabled = true;

        MeshInstance3D? glow = GetNodeOrNull<MeshInstance3D>("RuneGlow");
        if (glow?.MaterialOverride is StandardMaterial3D material)
        {
            StandardMaterial3D activeMaterial = material.Duplicate() as StandardMaterial3D ?? material;
            activeMaterial.EmissionEnergyMultiplier = 2.4f;
            glow.MaterialOverride = activeMaterial;
        }
    }

    private bool CanAcceptChestRewards()
    {
        InventoryService inventory = InventoryService.Instance;
        string primaryId = string.IsNullOrWhiteSpace(ItemId)
            ? "" : GameCatalog.NormalizeItemId(ItemId);
        int primaryQuantity = string.IsNullOrWhiteSpace(primaryId) ? 0 : Math.Max(0, ItemQuantity);
        string bonusId = string.IsNullOrWhiteSpace(BonusItemId)
            ? "" : GameCatalog.NormalizeItemId(BonusItemId);
        int bonusQuantity = string.IsNullOrWhiteSpace(bonusId) ? 0 : Math.Max(0, BonusItemQuantity);

        if (primaryQuantity > 0 && !inventory.CanAddItem(primaryId, primaryQuantity))
            return false;
        if (bonusQuantity > 0 && !inventory.CanAddItem(bonusId, bonusQuantity))
            return false;
        return true;
    }

    private bool OpenCache()
    {
        if (_cacheOpened || !AreRequiredRunesCompleted() || !CanAcceptChestRewards())
            return false;

        InventoryService inventory = InventoryService.Instance;
        string primaryId = string.IsNullOrWhiteSpace(ItemId)
            ? "" : GameCatalog.NormalizeItemId(ItemId);
        int primaryQuantity = string.IsNullOrWhiteSpace(primaryId) ? 0 : Math.Max(0, ItemQuantity);
        string bonusId = string.IsNullOrWhiteSpace(BonusItemId)
            ? "" : GameCatalog.NormalizeItemId(BonusItemId);
        int bonusQuantity = string.IsNullOrWhiteSpace(bonusId) ? 0 : Math.Max(0, BonusItemQuantity);

        // Grant only configured item rewards. Validate all capacity before mutation and
        // roll back the primary item if the secondary grant unexpectedly fails.
        if (primaryQuantity > 0 && !inventory.AddItem(primaryId, primaryQuantity))
            return false;
        if (bonusQuantity > 0 && !inventory.AddItem(bonusId, bonusQuantity))
        {
            if (primaryQuantity > 0) inventory.RemoveItem(primaryId, primaryQuantity);
            return false;
        }

        if (CurrencyReward > 0) inventory.AddCurrency(CurrencyReward);
        if (HealingReward > 0) GameState.Instance.Heal(HealingReward);
        if (EnergyReward > 0) GameState.Instance.RestoreEnergy(EnergyReward);

        // Commit persistent world state only after every configured reward is delivered.
        WorldPersistentState.Instance.MarkCacheOpened(Identifier);
        _cacheOpened = true;
        WorldService.Instance.RecordTreasureOpened();
        CacheOpened?.Invoke();
        SetDisabledState();
        if (!SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot))
            GD.PushWarning($"Treasure cache '{Identifier}' opened, but the checkpoint could not be written.");
        return true;
    }

    private bool GatherResource()
    {
        if (!CanAcceptResource()) return false;
        string id = GameCatalog.NormalizeItemId(ItemId);
        int quantity = Math.Max(1, ItemQuantity);
        if (!InventoryService.Instance.AddItem(id, quantity)) return false;

        _resourceDepleted = true;
        SetResourceVisible(false);
        if (PersistentWorldDrop && !string.IsNullOrWhiteSpace(Identifier))
        {
            WorldPersistentState.Instance.MarkWorldDropCollected(Identifier);
            if (!SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot))
                GD.PushWarning($"World resource '{Identifier}' was collected, but the checkpoint could not be written.");
        }
        else
        {
            _resourceRespawnRemaining = Math.Max(1, ResourceRespawnSeconds);
        }

        WorldService.Instance.RecordResourceGathered(id, quantity);
        if (!string.IsNullOrWhiteSpace(AdditionalQuestSignalId))
            QuestService.Instance.AddProgressBySignal(AdditionalQuestSignalId, quantity);
        return true;
    }

    private void SetResourceVisible(bool visible)
    {
        foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(this))
            mesh.Visible = visible;
        foreach (CollisionShape3D collider in FindDescendants<CollisionShape3D>(this))
            collider.Disabled = !visible;
    }

    private bool RestAtCampfire()
    {
        bool needsRest = GameState.Instance.Health < GameState.Instance.MaxHealth ||
            GameState.Instance.Energy < GameState.Instance.MaxEnergy ||
            GameState.Instance.Stamina < GameState.Instance.MaxStamina;
        if (!needsRest) return false;

        GameState.Instance.Heal(CampfireHealthRestore);
        GameState.Instance.RestoreEnergy(CampfireEnergyRestore);
        GameState.Instance.Stamina = Math.Min(
            GameState.Instance.MaxStamina,
            GameState.Instance.Stamina + Math.Max(0, CampfireStaminaRestore));
        QuestService.Instance.AddProgressBySignal("world.campfire_used");
        if (!SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot))
            GD.PushWarning($"Campfire '{Identifier}' was used, but the checkpoint could not be written.");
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
        SetDoorSolidCollisionEnabled(false);
        if (!SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot))
            GD.PushWarning($"Ancient door '{Identifier}' opened, but the checkpoint could not be written.");
    }

    private void ApplyOpenDoorState()
    {
        Rotation = new Vector3(
            Rotation.X,
            Rotation.Y + Mathf.DegToRad(DoorSwingDegrees),
            Rotation.Z);
        SetDoorSolidCollisionEnabled(false);
    }

    private void SetDoorSolidCollisionEnabled(bool enabled)
    {
        foreach (CollisionShape3D shape in FindDescendants<CollisionShape3D>(this))
        {
            // Preserve trigger/Area3D shapes; Unity only disables non-trigger colliders.
            Node? parent = shape.GetParent();
            bool belongsToArea = false;
            while (parent is not null && parent != this)
            {
                if (parent is Area3D)
                {
                    belongsToArea = true;
                    break;
                }
                parent = parent.GetParent();
            }
            if (!belongsToArea)
                shape.Disabled = !enabled;
        }
    }

    private Node3D? ResolveLinkedBridge()
    {
        string path = LinkedBridgePath.ToString();
        return string.IsNullOrWhiteSpace(path) ? null : GetNodeOrNull<Node3D>(LinkedBridgePath);
    }

    private bool ActivateLever()
    {
        if (_leverMoving || WorldPersistentState.Instance.IsMechanismActivated(Identifier))
            return false;
        Node3D? bridge = ResolveLinkedBridge();
        if (bridge is null) return false;

        _leverMoving = true;
        Tween tween = bridge.CreateTween();
        tween.TweenProperty(bridge, "position", bridge.Position + BridgeRaiseOffset,
                Math.Max(.1f, LeverMovementDuration))
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.InOut);
        tween.Finished += CompleteLeverActivation;
        return true;
    }

    private void CompleteLeverActivation()
    {
        _leverMoving = false;
        WorldPersistentState.Instance.MarkMechanismActivated(Identifier);
        WorldService.Instance.RecordMechanismActivated();
        if (!SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot))
            GD.PushWarning($"Ancient mechanism '{Identifier}' activated, but the checkpoint could not be written.");
    }

    private void SetDisabledState()
    {
        foreach (CollisionShape3D collider in FindDescendants<CollisionShape3D>(this))
            collider.Disabled = true;
        foreach (MeshInstance3D mesh in FindDescendants<MeshInstance3D>(this))
            mesh.Visible = false;
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;
        foreach (Node child in root.GetChildren())
            foreach (T descendant in FindDescendants<T>(child))
                yield return descendant;
    }
}
