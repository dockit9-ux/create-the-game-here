using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Connects the actual Blender-exported Mire hut props to persistent gameplay.
/// It is called only after an authored LOD0 chunk has entered the scene tree,
/// so every interaction collider shares the lifetime of its real rendered chest.
/// </summary>
public readonly record struct DrownedMireHutBindingSummary(
    int TreasureCaches,
    int CraftingStations);

public static class DrownedMireHutGameplayComposer
{
    private const string InteractionNodeName = "DrownedMireHutCacheInteraction";
    private const string CraftingNodeName = "DrownedMireHutCraftingInteraction";
    private const string VillagePrefix = "MireHut_";
    private const string LandingPrefix = "Mire_ReedwaterLanding_Hut_";
    private const string ChestSuffix = "_SupplyChest";
    private const string LidSuffix = "Lid";
    private static readonly Vector3 OpenLidOffset = new(0f, .19f, .035f);

    private readonly record struct CacheRewardProfile(
        string StableId,
        string ItemId,
        int ItemQuantity,
        int CurrencyReward,
        string BonusItemId,
        int BonusItemQuantity);

    private static readonly CacheRewardProfile[] RewardProfiles =
    [
        new("cache.drowned_mire.village.0", "item.healing_herb", 2, 22, "item.rift_shard", 1),
        new("cache.drowned_mire.village.1", "item.iron_ore", 2, 26, "item.rift_shard", 1),
        new("cache.drowned_mire.village.2", "item.healing_herb", 1, 24, "item.iron_ore", 1),
        new("cache.drowned_mire.village.3", "item.rift_shard", 2, 31, "item.healing_herb", 1),
        new("cache.drowned_mire.village.4", "item.iron_ore", 2, 34, "item.healing_herb", 1),
        new("cache.drowned_mire.village.5", "item.greater_healing_herb", 1, 38, "item.rift_shard", 1),
        new("cache.drowned_mire.reedwater.0", "item.rift_shard", 2, 30, "item.healing_herb", 1),
        new("cache.drowned_mire.reedwater.1", "item.iron_ore", 3, 34, "item.rift_shard", 1),
        new("cache.drowned_mire.reedwater.2", "item.healing_herb", 2, 28, "item.greater_healing_herb", 1),
        new("cache.drowned_mire.reedwater.3", "item.ember_core", 1, 42, "item.frost_essence", 1)
    ];

    public static string[] GetStableCacheIds() =>
        RewardProfiles.Select(profile => profile.StableId).ToArray();

    public static bool TryGetCacheProfile(
        string chestMeshName, out string stableId,
        out string itemId, out int itemQuantity,
        out string bonusItemId, out int bonusItemQuantity,
        out int currencyReward)
    {
        stableId = "";
        itemId = "";
        itemQuantity = 0;
        bonusItemId = "";
        bonusItemQuantity = 0;
        currencyReward = 0;

        if (!TryResolveProfileIndex(chestMeshName, out int profileIndex))
            return false;

        CacheRewardProfile profile = RewardProfiles[profileIndex];
        stableId = profile.StableId;
        itemId = profile.ItemId;
        itemQuantity = profile.ItemQuantity;
        bonusItemId = profile.BonusItemId;
        bonusItemQuantity = profile.BonusItemQuantity;
        currencyReward = profile.CurrencyReward;
        return true;
    }

    public static DrownedMireHutBindingSummary BindChunk(Node3D chunkRoot, string regionId)
    {
        ArgumentNullException.ThrowIfNull(chunkRoot);
        if (!GodotObject.IsInstanceValid(chunkRoot) ||
            !chunkRoot.IsInsideTree() ||
            GameCatalog.NormalizeRegionId(regionId) != "drowned_mire")
            return default;

        int cacheCount = 0;
        foreach (MeshInstance3D chestMesh in FindDescendants<MeshInstance3D>(chunkRoot).ToArray())
        {
            if (!TryResolveProfileIndex(chestMesh.Name.ToString(), out int profileIndex) ||
                chestMesh.GetNodeOrNull<WorldInteractable>(InteractionNodeName) is not null)
                continue;

            CacheRewardProfile profile = RewardProfiles[profileIndex];
            if (!GameCatalog.Items.ContainsKey(profile.ItemId) ||
                !GameCatalog.Items.ContainsKey(profile.BonusItemId) ||
                profile.ItemQuantity <= 0 ||
                profile.BonusItemQuantity <= 0)
            {
                GD.PushError($"[EOTR][MIRE_CACHE] Invalid reward profile '{profile.StableId}'.");
                continue;
            }

            var interaction = new WorldInteractable
            {
                Name = InteractionNodeName,
                Kind = WorldInteractable.InteractableKind.Chest
            };
            interaction.ConfigureTreasureCache(
                profile.StableId,
                profile.ItemId,
                profile.ItemQuantity,
                profile.CurrencyReward,
                profile.BonusItemId,
                profile.BonusItemQuantity);

            interaction.AddChild(new CollisionShape3D
            {
                Name = "InteractionShape",
                Position = new Vector3(0f, .10f, 0f),
                Shape = new BoxShape3D { Size = new Vector3(1.15f, 1.0f, 1.05f) }
            });

            // The physics body is a child of the real imported chest mesh. When
            // this LOD0 cell unloads, the interaction disappears with the asset.
            chestMesh.AddChild(interaction);

            Node3D? lid = FindNodeByName<Node3D>(
                chunkRoot, chestMesh.Name.ToString() + LidSuffix);
            if (lid is not null)
            {
                if (WorldPersistentState.Instance is not null &&
                    GodotObject.IsInstanceValid(WorldPersistentState.Instance) &&
                    WorldPersistentState.Instance.IsCacheOpened(profile.StableId))
                {
                    lid.Position += OpenLidOffset;
                }
                else
                {
                    interaction.CacheOpened += () => AnimateOpenLid(lid);
                }
            }

            cacheCount++;
        }

        int craftingCount = BindVillageCraftingStation(chunkRoot);
        return new DrownedMireHutBindingSummary(cacheCount, craftingCount);
    }

    private static int BindVillageCraftingStation(Node3D chunkRoot)
    {
        // This is the source Blender worktable in the first stilt hut, not a
        // replacement prop. It opens the existing bilingual CraftingService UI.
        Node3D? workTable = FindNodeByName<Node3D>(
            chunkRoot, "MireHut_0_WorkTableTop");
        if (workTable is null ||
            workTable.GetNodeOrNull<WorldInteractable>(CraftingNodeName) is not null)
            return 0;

        var station = new WorldInteractable
        {
            Name = CraftingNodeName,
            Kind = WorldInteractable.InteractableKind.CraftingStation,
            Identifier = "station.drowned_mire.village.0"
        };
        station.AddChild(new CollisionShape3D
        {
            Name = "InteractionShape",
            Position = new Vector3(0f, .34f, 0f),
            Shape = new BoxShape3D { Size = new Vector3(1.45f, 1.15f, 1.2f) }
        });
        workTable.AddChild(station);
        return 1;
    }

    private static void AnimateOpenLid(Node3D lid)
    {
        if (!GodotObject.IsInstanceValid(lid) || !lid.IsInsideTree())
            return;

        Tween tween = lid.CreateTween();
        tween.TweenProperty(
            lid, "position", lid.Position + OpenLidOffset, .28f)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
    }

    private static bool TryResolveProfileIndex(string nodeName, out int profileIndex)
    {
        profileIndex = -1;
        if (TryReadNumericSuffix(nodeName, VillagePrefix, ChestSuffix, out int villageIndex) &&
            villageIndex is >= 0 and < 6)
        {
            profileIndex = villageIndex;
            return true;
        }

        if (TryReadNumericSuffix(nodeName, LandingPrefix, ChestSuffix, out int landingIndex) &&
            landingIndex is >= 0 and < 4)
        {
            profileIndex = 6 + landingIndex;
            return true;
        }

        return false;
    }

    private static bool TryReadNumericSuffix(
        string value, string prefix, string suffix, out int index)
    {
        index = -1;
        if (!value.StartsWith(prefix, StringComparison.Ordinal) ||
            !value.EndsWith(suffix, StringComparison.Ordinal) ||
            value.Length <= prefix.Length + suffix.Length)
            return false;

        string token = value[prefix.Length..^suffix.Length];
        return int.TryParse(token, out index);
    }

    private static Node3D? FindNodeByName<T>(Node root, string exactName)
        where T : Node3D
    {
        foreach (T node in FindDescendants<T>(root))
        {
            if (string.Equals(node.Name.ToString(), exactName, StringComparison.Ordinal))
                return node;
        }
        return null;
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        if (root is T match)
            yield return match;

        foreach (Node child in root.GetChildren())
        {
            foreach (T nested in FindDescendants<T>(child))
                yield return nested;
        }
    }
}
