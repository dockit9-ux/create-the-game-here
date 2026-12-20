using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public sealed record WorldInteriorActivityDefinition(
    string InteriorId,
    string ActivityId,
    WorldInteractable.InteractableKind Kind,
    Vector3 LocalOffset,
    string ItemId = "",
    int ItemQuantity = 0,
    int CurrencyReward = 0,
    string ResourceNameArabic = "مورد",
    string ResourceNameEnglish = "Resource",
    string ShopkeeperRoleId = "trader",
    string ShopkeeperNameArabic = "التاجر",
    string ShopkeeperNameEnglish = "Trader");

/// <summary>
/// Persistent, data-driven activities bound to the furniture and fixtures
/// authored into the Blender interior kits. Rewards use existing game items.
/// </summary>
public static class WorldInteriorActivityCatalog
{
    private static readonly WorldInteriorActivityDefinition[] Definitions =
    [
        // Verdant Reach: shelter, cave harvesting, tower cache and village trade.
        new("loc.verdant.mira", "campfire", WorldInteractable.InteractableKind.Campfire, new(0, .72f, 3.2f)),
        new("loc.verdant.mira", "cache.supplies", WorldInteractable.InteractableKind.Chest, new(5.8f, .72f, -.45f), "item.healing_herb", 2, 22),
        new("loc.verdant.rootbound_cavern", "vein.rift_shard", WorldInteractable.InteractableKind.Resource, new(-5.6f, .72f, 4.0f), "item.rift_shard", 2, 0, "شظايا الصدع", "Rift Shards"),
        new("loc.verdant.rootbound_cavern", "cache.ancient_supplies", WorldInteractable.InteractableKind.Chest, new(5.8f, .72f, -.5f), "item.greater_healing_herb", 1, 36),
        new("loc.verdant.watchtower", "cache.signal_keeper", WorldInteractable.InteractableKind.Chest, new(2.8f, .72f, -2.2f), "item.ancient_key", 1, 0),
        new("loc.verdant.watchtower", "vein.rift_shard", WorldInteractable.InteractableKind.Resource, new(-4.0f, .72f, 3.0f), "item.rift_shard", 1, 0, "شظية الصدع", "Rift Shard"),
        new("loc.verdant.willowhaven", "merchant.lina", WorldInteractable.InteractableKind.Shopkeeper, new(0, .72f, -5.7f), ShopkeeperRoleId: "trader", ShopkeeperNameArabic: "لينا", ShopkeeperNameEnglish: "Lina"),

        // Ember Scar: ore veins, anvil crafting, a working blacksmith and camp recovery.
        new("loc.ember.obsidian_mine", "vein.iron_ore", WorldInteractable.InteractableKind.Resource, new(-3.2f, .72f, 2.5f), "item.iron_ore", 3, 0, "خام الحديد", "Iron Ore"),
        new("loc.ember.obsidian_mine", "vein.ember_core", WorldInteractable.InteractableKind.Resource, new(5.0f, .72f, 3.8f), "item.ember_core", 1, 0, "قلب الجمر", "Ember Core"),
        new("loc.ember.obsidian_mine", "cache.miner", WorldInteractable.InteractableKind.Chest, new(4.0f, .72f, -5.5f), "item.rift_shard", 1, 42),
        new("loc.ember.ashen_forge", "crafting.anvil", WorldInteractable.InteractableKind.CraftingStation, new(-3.3f, .72f, -.4f)),
        new("loc.ember.ashen_forge", "merchant.tarek", WorldInteractable.InteractableKind.Shopkeeper, new(4.2f, .72f, -.8f), ShopkeeperRoleId: "blacksmith", ShopkeeperNameArabic: "طارق", ShopkeeperNameEnglish: "Tarek"),
        new("loc.ember.ashen_forge", "cache.forge_stock", WorldInteractable.InteractableKind.Chest, new(0, .72f, -5.5f), "item.iron_ore", 2, 50),
        new("loc.ember.ashfall_camp", "campfire", WorldInteractable.InteractableKind.Campfire, new(0, .72f, 3.2f)),
        new("loc.ember.ashfall_camp", "cache.ashfall", WorldInteractable.InteractableKind.Chest, new(5.8f, .72f, -.45f), "item.ember_core", 1, 35),

        // Frostveil: rare frost materials, an observatory cache and herbal aid.
        new("loc.frost.blueglass_cavern", "vein.frost_essence", WorldInteractable.InteractableKind.Resource, new(-5.0f, .72f, 4.0f), "item.frost_essence", 2, 0, "جوهر الصقيع", "Frost Essence"),
        new("loc.frost.blueglass_cavern", "cache.blueglass", WorldInteractable.InteractableKind.Chest, new(5.8f, .72f, -.5f), "item.rift_shard", 1, 48),
        new("loc.frost.windward_observatory", "vein.frost_essence", WorldInteractable.InteractableKind.Resource, new(-3.6f, .72f, 1.2f), "item.frost_essence", 1, 0, "جوهر الصقيع", "Frost Essence"),
        new("loc.frost.windward_observatory", "cache.star_charts", WorldInteractable.InteractableKind.Chest, new(4.8f, .72f, -2.7f), "item.rift_shard", 2, 70),
        new("loc.frost.frostholm_refuge", "campfire", WorldInteractable.InteractableKind.Campfire, new(0, .72f, 3.2f)),
        new("loc.frost.frostholm_refuge", "merchant.edda", WorldInteractable.InteractableKind.Shopkeeper, new(5.8f, .72f, -.45f), ShopkeeperRoleId: "herbalist", ShopkeeperNameArabic: "إيدا", ShopkeeperNameEnglish: "Edda"),

        // Drowned Mire: salvaged ferry cargo, chapel relics and a local apothecary.
        new("loc.mire.sunken_ferry", "cache.ferry_manifest", WorldInteractable.InteractableKind.Chest, new(-4.5f, .72f, 4.2f), "item.rift_shard", 2, 58),
        new("loc.mire.sunken_ferry", "vein.ferry_salvage", WorldInteractable.InteractableKind.Resource, new(6.2f, .72f, -2.0f), "item.iron_ore", 2, 0, "خردة معدنية", "Iron Salvage"),
        new("loc.mire.drowned_chapel", "cache.chapel_reliquary", WorldInteractable.InteractableKind.Chest, new(0, .72f, -4.2f), "item.ancient_key", 1, 80),
        new("loc.mire.drowned_chapel", "vein.chapel_shard", WorldInteractable.InteractableKind.Resource, new(-3.0f, .72f, 3.0f), "item.rift_shard", 1, 0, "شظية الصدع", "Rift Shard"),
        new("loc.mire.reedwater_landing", "campfire", WorldInteractable.InteractableKind.Campfire, new(0, .72f, -6.5f)),
        new("loc.mire.reedwater_landing", "merchant.nour", WorldInteractable.InteractableKind.Shopkeeper, new(6.9f, .72f, -3.8f), ShopkeeperRoleId: "herbalist", ShopkeeperNameArabic: "نور", ShopkeeperNameEnglish: "Nour"),

        // Hollow Citadel: late-game materials, archive cache and final reliquary.
        new("loc.citadel.ashen_archive", "vein.archive_shard", WorldInteractable.InteractableKind.Resource, new(0, .72f, -1.3f), "item.rift_shard", 2, 0, "شظايا الصدع", "Rift Shards"),
        new("loc.citadel.ashen_archive", "cache.archivist", WorldInteractable.InteractableKind.Chest, new(4.2f, .72f, 4.5f), "item.riftsteel_ingot", 1, 95),
        new("loc.citadel.void_vault", "cache.final_reliquary", WorldInteractable.InteractableKind.Chest, new(0, .72f, -4.0f), "item.riftsteel_ingot", 2, 180),
        new("loc.citadel.void_vault", "vein.void_shard", WorldInteractable.InteractableKind.Resource, new(-5.8f, .72f, 3.0f), "item.rift_shard", 2, 0, "شظايا الفراغ", "Void Shards"),
        new("loc.citadel.last_vigil", "campfire", WorldInteractable.InteractableKind.Campfire, new(0, .72f, 3.2f)),
        new("loc.citadel.last_vigil", "cache.last_vigil", WorldInteractable.InteractableKind.Chest, new(5.8f, .72f, -.45f), "item.rift_elixir", 1, 110)
    ];

    public static IReadOnlyList<WorldInteriorActivityDefinition> All => Definitions;

    public static IReadOnlyList<WorldInteriorActivityDefinition> ForInterior(string interiorId) =>
        Definitions.Where(item => item.InteriorId == interiorId).ToArray();

    public static IReadOnlyList<WorldInteriorActivityDefinition> ForRegion(string regionId)
    {
        string normalized = GameCatalog.NormalizeRegionId(regionId);
        return Definitions.Where(item =>
            WorldInteriorCatalog.TryGet(item.InteriorId, out WorldInteriorDefinition room) &&
            room.RegionId == normalized).ToArray();
    }

    public static bool Validate(out string failure)
    {
        failure = "";
        if (Definitions.Length < 30)
        {
            failure = $"Only {Definitions.Length} interior activities were catalogued; expected at least 30.";
            return false;
        }

        string[] ids = Definitions.Select(item => item.InteriorId + "/" + item.ActivityId).ToArray();
        if (ids.Any(string.IsNullOrWhiteSpace) ||
            ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
        {
            failure = "Interior activity IDs must be non-empty and unique within each room.";
            return false;
        }

        foreach (WorldInteriorDefinition room in WorldInteriorCatalog.All)
        {
            if (!Definitions.Any(item => item.InteriorId == room.Id))
            {
                failure = $"Interior '{room.Id}' has no gameplay activity.";
                return false;
            }
        }

        foreach (WorldInteriorActivityDefinition item in Definitions)
        {
            if (!WorldInteriorCatalog.TryGet(item.InteriorId, out _) ||
                ((item.Kind is WorldInteractable.InteractableKind.Chest or WorldInteractable.InteractableKind.Resource) &&
                 (string.IsNullOrWhiteSpace(item.ItemId) ||
                  !GameCatalog.Items.ContainsKey(GameCatalog.NormalizeItemId(item.ItemId)))))
            {
                failure = $"Interior activity '{item.ActivityId}' references an unknown room or item.";
                return false;
            }
        }

        return true;
    }
}

public static class WorldInteriorActivityComposer
{
    public static int Compose(Node3D regionRoot, string regionId)
    {
        int created = 0;
        foreach (WorldInteriorActivityDefinition definition in WorldInteriorActivityCatalog.ForRegion(regionId))
        {
            if (!WorldInteriorCatalog.TryGet(definition.InteriorId, out WorldInteriorDefinition room))
                continue;

            var interactable = new WorldInteractable
            {
                Name = "InteriorActivity_" + definition.InteriorId.Replace('.', '_') + "_" +
                    definition.ActivityId.Replace('.', '_'),
                Kind = definition.Kind,
                Identifier = "interior." + definition.InteriorId + "." + definition.ActivityId,
                ItemId = definition.ItemId,
                ItemQuantity = Math.Max(0, definition.ItemQuantity),
                CurrencyReward = Math.Max(0, definition.CurrencyReward),
                HealingReward = 0,
                EnergyReward = 0,
                PersistentWorldDrop = true,
                ResourceNameArabic = definition.ResourceNameArabic,
                ResourceNameEnglish = definition.ResourceNameEnglish,
                ShopkeeperRoleId = definition.ShopkeeperRoleId,
                ShopkeeperNameArabic = definition.ShopkeeperNameArabic,
                ShopkeeperNameEnglish = definition.ShopkeeperNameEnglish,
                Position = room.Center + definition.LocalOffset,
                CollisionLayer = 0,
                CollisionMask = 0
            };

            if (definition.Kind == WorldInteractable.InteractableKind.Campfire)
            {
                interactable.CampfireHealthRestore = 55;
                interactable.CampfireEnergyRestore = 60;
                interactable.CampfireStaminaRestore = 65;
            }

            interactable.AddChild(new CollisionShape3D
            {
                Name = "ActivityInteractionShape",
                Shape = new SphereShape3D { Radius = .72f }
            });
            regionRoot.AddChild(interactable);
            created++;
        }

        return created;
    }
}
