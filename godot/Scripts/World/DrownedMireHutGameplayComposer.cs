using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Adds persistent gameplay Areas at the exact positions of the chest and worktable
/// meshes authored by Blender. The source mesh is merged into each 28m LOD0 chunk,
/// so interactions are spatial children of that chunk rather than name lookups.
/// They unload with the streamed cell and are reconstructed from saved stable IDs.
/// </summary>
public readonly record struct DrownedMireHutBindingSummary(
    int TreasureCaches,
    int CraftingStations);

public static class DrownedMireHutGameplayComposer
{
    private const string CacheNodePrefix = "MireTreasureCacheInteraction_";
    private const string CraftingNodeName = "MireHutCraftingStationInteraction";
    private static readonly (float X, float SourceY)[] VillageHuts =
    [
        (-10f, 9f), (-5f, 13f), (5f, 13f),
        (10f, 8f), (-9f, 17f), (9f, 18f)
    ];
    private static readonly (float OffsetX, float OffsetY)[] ReedwaterHuts =
    [
        (-5.8f, 7f), (0f, 9f), (6f, 6.5f), (-3f, -7f)
    ];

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

    /// <summary>
    /// Blender source coordinates are (X, Y, Z-up); Godot region coordinates
    /// are (X, Z-up converted to Y, -Y converted to Z).
    /// </summary>
    public static Vector3 GetChestRegionPosition(int profileIndex)
    {
        if (profileIndex < 0 || profileIndex >= RewardProfiles.Length)
            throw new ArgumentOutOfRangeException(nameof(profileIndex));

        float hutX;
        float hutSourceY;
        float floorZ;
        int variant;

        if (profileIndex < VillageHuts.Length)
        {
            (hutX, hutSourceY) = VillageHuts[profileIndex];
            float platformCenterZ =
                WorldBuilder.DrownedMireTerrainHeight(hutX, hutSourceY) + .65f;
            floorZ = platformCenterZ + .175f;
            variant = profileIndex;
        }
        else
        {
            int landingIndex = profileIndex - VillageHuts.Length;
            (float offsetX, float offsetY) = ReedwaterHuts[landingIndex];
            hutX = 39f + offsetX;
            hutSourceY = -36f + offsetY;
            float platformCenterZ =
                WorldBuilder.DrownedMireTerrainHeight(hutX, hutSourceY, 902 + landingIndex) + 1f;
            floorZ = platformCenterZ + .19f;
            variant = landingIndex + VillageHuts.Length;
        }

        float chestX = hutX + (variant % 2 == 0 ? .90f : -.90f);
        float chestSourceY = hutSourceY + .77f;
        float chestSourceZ = floorZ + .43f;
        return new Vector3(chestX, chestSourceZ, -chestSourceY);
    }

    /// <summary>Exact center of the source work table in MireHut_0.</summary>
    public static Vector3 GetWorkTableRegionPosition()
    {
        (float hutX, float hutSourceY) = VillageHuts[0];
        float floorZ =
            WorldBuilder.DrownedMireTerrainHeight(hutX, hutSourceY) + .65f + .175f;
        float tableX = hutX + .47f;
        float tableSourceY = hutSourceY + .16f;
        float tableSourceZ = floorZ + .78f;
        return new Vector3(tableX, tableSourceZ, -tableSourceY);
    }

    public static Vector2I GetChestCellKey(int profileIndex)
    {
        Vector3 position = GetChestRegionPosition(profileIndex);
        return RegionalEnvironmentChunkStreamer.GetCellKey(
            new Vector2(position.X, position.Z));
    }

    public static DrownedMireHutBindingSummary BindChunk(
        Node3D chunkRoot,
        Node3D regionSpace,
        string regionId,
        int godotCellX,
        int godotCellY)
    {
        ArgumentNullException.ThrowIfNull(chunkRoot);
        ArgumentNullException.ThrowIfNull(regionSpace);

        if (!GodotObject.IsInstanceValid(chunkRoot) ||
            !GodotObject.IsInstanceValid(regionSpace) ||
            !chunkRoot.IsInsideTree() ||
            !regionSpace.IsInsideTree() ||
            GameCatalog.NormalizeRegionId(regionId) != "drowned_mire")
            return default;

        int cacheCount = 0;
        for (int profileIndex = 0; profileIndex < RewardProfiles.Length; profileIndex++)
        {
            if (GetChestCellKey(profileIndex) != new Vector2I(godotCellX, godotCellY))
                continue;

            string nodeName = CacheNodePrefix + profileIndex.ToString("00");
            if (chunkRoot.GetNodeOrNull<WorldInteractable>(nodeName) is not null)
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

            Vector3 regionPosition = GetChestRegionPosition(profileIndex);
            var interaction = new WorldInteractable
            {
                Name = nodeName,
                Kind = WorldInteractable.InteractableKind.Chest,
                Position = chunkRoot.ToLocal(regionSpace.ToGlobal(regionPosition))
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

            // The FBX cell contains merged visual geometry. This Area3D is located
            // at the original chest center and shares the cell's complete lifetime.
            chunkRoot.AddChild(interaction);
            cacheCount++;
        }

        int craftingCount = 0;
        Vector3 tablePosition = GetWorkTableRegionPosition();
        Vector2I tableCell = RegionalEnvironmentChunkStreamer.GetCellKey(
            new Vector2(tablePosition.X, tablePosition.Z));
        if (tableCell == new Vector2I(godotCellX, godotCellY) &&
            chunkRoot.GetNodeOrNull<WorldInteractable>(CraftingNodeName) is null)
        {
            var station = new WorldInteractable
            {
                Name = CraftingNodeName,
                Kind = WorldInteractable.InteractableKind.CraftingStation,
                Identifier = "station.drowned_mire.village.0",
                Position = chunkRoot.ToLocal(regionSpace.ToGlobal(tablePosition))
            };
            station.AddChild(new CollisionShape3D
            {
                Name = "InteractionShape",
                Position = new Vector3(0f, .34f, 0f),
                Shape = new BoxShape3D { Size = new Vector3(1.45f, 1.15f, 1.2f) }
            });
            chunkRoot.AddChild(station);
            craftingCount = 1;
        }

        return new DrownedMireHutBindingSummary(cacheCount, craftingCount);
    }
}
