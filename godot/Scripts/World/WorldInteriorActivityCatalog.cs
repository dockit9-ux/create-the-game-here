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
    string ShopkeeperNameEnglish = "Trader",
    string MerchantId = "");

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
        new("loc.verdant.willowhaven", "merchant.lina", WorldInteractable.InteractableKind.Shopkeeper, new(0, .72f, -5.7f), ShopkeeperRoleId: "herbalist", ShopkeeperNameArabic: "لينا", ShopkeeperNameEnglish: "Lina", MerchantId: "merchant.verdant.lina"),

        // Ember Scar: ore veins, anvil crafting, a working blacksmith and camp recovery.
        new("loc.ember.obsidian_mine", "vein.iron_ore", WorldInteractable.InteractableKind.Resource, new(-3.2f, .72f, 2.5f), "item.iron_ore", 3, 0, "خام الحديد", "Iron Ore"),
        new("loc.ember.obsidian_mine", "vein.ember_core", WorldInteractable.InteractableKind.Resource, new(5.0f, .72f, 3.8f), "item.ember_core", 1, 0, "قلب الجمر", "Ember Core"),
        new("loc.ember.obsidian_mine", "cache.miner", WorldInteractable.InteractableKind.Chest, new(4.0f, .72f, -5.5f), "item.rift_shard", 1, 42),
        new("loc.ember.ashen_forge", "crafting.anvil", WorldInteractable.InteractableKind.CraftingStation, new(-3.3f, .72f, -.4f)),
        new("loc.ember.ashen_forge", "merchant.tarek", WorldInteractable.InteractableKind.Shopkeeper, new(4.2f, .72f, -.8f), ShopkeeperRoleId: "blacksmith", ShopkeeperNameArabic: "طارق", ShopkeeperNameEnglish: "Tarek", MerchantId: "merchant.ember.tarek"),
        new("loc.ember.ashen_forge", "cache.forge_stock", WorldInteractable.InteractableKind.Chest, new(0, .72f, -5.5f), "item.iron_ore", 2, 50),
        new("loc.ember.ashfall_camp", "campfire", WorldInteractable.InteractableKind.Campfire, new(0, .72f, 3.2f)),
        new("loc.ember.ashfall_camp", "cache.ashfall", WorldInteractable.InteractableKind.Chest, new(5.8f, .72f, -.45f), "item.ember_core", 1, 35),

        // Frostveil: rare frost materials, an observatory cache and herbal aid.
        new("loc.frost.blueglass_cavern", "vein.frost_essence", WorldInteractable.InteractableKind.Resource, new(-5.0f, .72f, 4.0f), "item.frost_essence", 2, 0, "جوهر الصقيع", "Frost Essence"),
        new("loc.frost.blueglass_cavern", "cache.blueglass", WorldInteractable.InteractableKind.Chest, new(5.8f, .72f, -.5f), "item.rift_shard", 1, 48),
        new("loc.frost.windward_observatory", "vein.frost_essence", WorldInteractable.InteractableKind.Resource, new(-3.6f, .72f, 1.2f), "item.frost_essence", 1, 0, "جوهر الصقيع", "Frost Essence"),
        new("loc.frost.windward_observatory", "cache.star_charts", WorldInteractable.InteractableKind.Chest, new(4.8f, .72f, -2.7f), "item.rift_shard", 2, 70),
        new("loc.frost.frostholm_refuge", "campfire", WorldInteractable.InteractableKind.Campfire, new(0, .72f, 3.2f)),
        new("loc.frost.frostholm_refuge", "merchant.edda", WorldInteractable.InteractableKind.Shopkeeper, new(5.8f, .72f, -.45f), ShopkeeperRoleId: "trader", ShopkeeperNameArabic: "إيدا", ShopkeeperNameEnglish: "Edda", MerchantId: "merchant.frost.edda"),

        // Drowned Mire: salvaged ferry cargo, chapel relics and a local apothecary.
        new("loc.mire.sunken_ferry", "cache.ferry_manifest", WorldInteractable.InteractableKind.Chest, new(-4.5f, .72f, 4.2f), "item.rift_shard", 2, 58),
        new("loc.mire.sunken_ferry", "vein.ferry_salvage", WorldInteractable.InteractableKind.Resource, new(6.2f, .72f, -2.0f), "item.iron_ore", 2, 0, "خردة معدنية", "Iron Salvage"),
        new("loc.mire.drowned_chapel", "cache.chapel_reliquary", WorldInteractable.InteractableKind.Chest, new(0, .72f, -4.2f), "item.ancient_key", 1, 80),
        new("loc.mire.drowned_chapel", "vein.chapel_shard", WorldInteractable.InteractableKind.Resource, new(-3.0f, .72f, 3.0f), "item.rift_shard", 1, 0, "شظية الصدع", "Rift Shard"),
        new("loc.mire.reedwater_landing", "campfire", WorldInteractable.InteractableKind.Campfire, new(0, .72f, -6.5f)),
        new("loc.mire.reedwater_landing", "merchant.nour", WorldInteractable.InteractableKind.Shopkeeper, new(6.9f, .72f, -3.8f), ShopkeeperRoleId: "herbalist", ShopkeeperNameArabic: "نور", ShopkeeperNameEnglish: "Nour", MerchantId: "merchant.mire.nour"),

        // Hollow Citadel: late-game materials, archive cache and final reliquary.
        new("loc.citadel.ashen_archive", "vein.archive_shard", WorldInteractable.InteractableKind.Resource, new(0, .72f, -1.3f), "item.rift_shard", 2, 0, "شظايا الصدع", "Rift Shards"),
        new("loc.citadel.ashen_archive", "cache.archivist", WorldInteractable.InteractableKind.Chest, new(4.2f, .72f, 4.5f), "item.riftsteel_ingot", 1, 95),
        new("loc.citadel.void_vault", "cache.final_reliquary", WorldInteractable.InteractableKind.Chest, new(0, .72f, -4.0f), "item.riftsteel_ingot", 2, 180),
        new("loc.citadel.void_vault", "vein.void_shard", WorldInteractable.InteractableKind.Resource, new(-5.8f, .72f, 3.0f), "item.rift_shard", 2, 0, "شظايا الفراغ", "Void Shards"),
        new("loc.citadel.last_vigil", "campfire", WorldInteractable.InteractableKind.Campfire, new(0, .72f, 3.2f)),
        new("loc.citadel.last_vigil", "merchant.khal", WorldInteractable.InteractableKind.Shopkeeper, new(0, .72f, -1.4f), ShopkeeperRoleId: "blacksmith", ShopkeeperNameArabic: "خال", ShopkeeperNameEnglish: "Khal", MerchantId: "merchant.citadel.khal"),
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
            if (!WorldInteriorCatalog.TryGet(item.InteriorId, out WorldInteriorDefinition room) ||
                ((item.Kind is WorldInteractable.InteractableKind.Chest or WorldInteractable.InteractableKind.Resource) &&
                 (string.IsNullOrWhiteSpace(item.ItemId) ||
                  !GameCatalog.Items.ContainsKey(GameCatalog.NormalizeItemId(item.ItemId)))))
            {
                failure = $"Interior activity '{item.ActivityId}' references an unknown room or item.";
                return false;
            }

            if (item.Kind == WorldInteractable.InteractableKind.Shopkeeper &&
                (string.IsNullOrWhiteSpace(item.MerchantId) ||
                 !RegionPopulationCatalog.ShopkeepersFor(room.RegionId)
                    .Any(merchant => merchant.MerchantId == item.MerchantId)))
            {
                failure = $"Interior shop activity '{item.ActivityId}' has no matching original merchant rig.";
                return false;
            }
        }

        return true;
    }
}

public static class WorldInteriorActivityComposer
{
    internal static void AddTreasureChestVisual(WorldInteractable parent)
    {
        StandardMaterial3D wood = new()
        {
            AlbedoColor = new Color(.20f, .075f, .032f),
            Metallic = .08f,
            Roughness = .74f
        };
        StandardMaterial3D darkWood = new()
        {
            AlbedoColor = new Color(.075f, .028f, .016f),
            Metallic = .12f,
            Roughness = .62f
        };
        StandardMaterial3D iron = new()
        {
            AlbedoColor = new Color(.34f, .42f, .50f),
            Metallic = .88f,
            Roughness = .26f
        };
        StandardMaterial3D crystal = new()
        {
            AlbedoColor = new Color(.40f, .22f, .88f),
            Metallic = .34f,
            Roughness = .22f,
            EmissionEnabled = true,
            Emission = new Color(.16f, .06f, .42f),
            EmissionEnergyMultiplier = .65f
        };

        AddMesh(parent, new BoxMesh { Size = new Vector3(.94f, .50f, .68f) },
            new Vector3(0, -.28f, 0), wood);
        AddMesh(parent, new BoxMesh { Size = new Vector3(.98f, .18f, .72f) },
            new Vector3(0, .065f, 0), darkWood);
        foreach (float x in new[] { -.31f, .31f })
        {
            AddMesh(parent, new BoxMesh { Size = new Vector3(.085f, .57f, .74f) },
                new Vector3(x, -.24f, 0), iron);
        }
        AddMesh(parent, new BoxMesh { Size = new Vector3(.22f, .22f, .06f) },
            new Vector3(0, -.12f, .38f), iron);
        AddMesh(parent, new SphereMesh { Radius = .075f, Height = .15f, RadialSegments = 12, Rings = 6 },
            new Vector3(0, -.12f, .425f), crystal);
    }

    private static void AddResourceVeinVisual(WorldInteractable parent, string itemId)
    {
        Color color = itemId switch
        {
            "item.frost_essence" => new Color(.32f, .82f, 1.0f),
            "item.ember_core" => new Color(1.0f, .27f, .055f),
            "item.rift_shard" => new Color(.58f, .24f, .96f),
            "item.iron_ore" => new Color(.48f, .52f, .58f),
            _ => new Color(.28f, .72f, .54f)
        };
        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Metallic = itemId == "item.iron_ore" ? .82f : .38f,
            Roughness = .28f,
            EmissionEnabled = itemId != "item.iron_ore",
            Emission = color.Darkened(.48f),
            EmissionEnergyMultiplier = itemId == "item.iron_ore" ? 0f : .72f
        };

        if (itemId == "item.iron_ore")
        {
            AddMesh(parent, new SphereMesh { Radius = .34f, Height = .60f, RadialSegments = 10, Rings = 6 },
                new Vector3(-.2f, -.18f, 0), material, new Vector3(.18f, .2f, -.22f));
            AddMesh(parent, new SphereMesh { Radius = .28f, Height = .48f, RadialSegments = 10, Rings = 6 },
                new Vector3(.23f, -.22f, .08f), material, new Vector3(-.12f, .1f, .2f));
            return;
        }

        Vector3[] offsets =
        [
            new(-.24f, -.13f, 0),
            new(.18f, -.16f, .07f),
            new(0, -.06f, -.17f)
        ];
        Vector3[] rotations =
        [
            new(0, 0, -.20f),
            new(.12f, .48f, .24f),
            new(-.18f, -.35f, -.08f)
        ];
        float[] heights = [.72f, .58f, .88f];
        for (int index = 0; index < offsets.Length; index++)
        {
            AddMesh(parent,
                new CylinderMesh
                {
                    TopRadius = .025f,
                    BottomRadius = .17f,
                    Height = heights[index],
                    RadialSegments = 6,
                    Rings = 1
                },
                offsets[index], material, rotations[index]);
        }
    }

    private static MeshInstance3D AddMesh(
        Node parent, Mesh mesh, Vector3 localPosition, Material material, Vector3? rotation = null)
    {
        var instance = new MeshInstance3D
        {
            Name = "AuthoredInteriorActivityVisual_" + parent.GetChildCount(),
            Mesh = mesh,
            MaterialOverride = material,
            Position = localPosition,
            Rotation = rotation ?? Vector3.Zero,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On
        };
        parent.AddChild(instance);
        return instance;
    }

    public static int Compose(Node3D regionRoot, string regionId)
    {
        int created = 0;
        foreach (WorldInteriorActivityDefinition definition in WorldInteriorActivityCatalog.ForRegion(regionId))
        {
            if (!WorldInteriorCatalog.TryGet(definition.InteriorId, out WorldInteriorDefinition room))
                continue;

            // Merchant rig and interaction are composed from RegionPopulationCatalog
            // using the original skinned FBX. Never create a second invisible seller.
            if (definition.Kind == WorldInteractable.InteractableKind.Shopkeeper)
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

            if (definition.Kind == WorldInteractable.InteractableKind.Chest)
                AddTreasureChestVisual(interactable);
            else if (definition.Kind == WorldInteractable.InteractableKind.Resource)
                AddResourceVeinVisual(interactable, definition.ItemId);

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
