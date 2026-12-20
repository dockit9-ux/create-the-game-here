using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

/// <summary>
/// Turns the original thirty Blender settlement buildings into usable village
/// services. The FBX node names and transforms are the source of truth for
/// placement; this code deliberately does not duplicate Blender coordinates.
/// </summary>
public static class RegionSettlementServiceComposer
{
    private sealed record ServiceRule(
        WorldInteractable.InteractableKind Kind,
        string ShopRole = "",
        string NameArabic = "",
        string NameEnglish = "");

    private static readonly IReadOnlyDictionary<string, ServiceRule> ServiceRules =
        new Dictionary<string, ServiceRule>(StringComparer.Ordinal)
        {
            ["home"] = new(WorldInteractable.InteractableKind.Campfire),
            ["stilt_home"] = new(WorldInteractable.InteractableKind.Campfire),
            ["ruined_home"] = new(WorldInteractable.InteractableKind.Campfire),
            ["herbalist"] = new(WorldInteractable.InteractableKind.Shopkeeper,
                "herbalist", "عشّاب القرية", "Village Herbalist"),
            ["apothecary"] = new(WorldInteractable.InteractableKind.Shopkeeper,
                "herbalist", "عشّاب القرية", "Village Apothecary"),
            ["workshop"] = new(WorldInteractable.InteractableKind.CraftingStation),
            ["netmaker"] = new(WorldInteractable.InteractableKind.CraftingStation),
            ["fishery"] = new(WorldInteractable.InteractableKind.CraftingStation),
            ["smithy"] = new(WorldInteractable.InteractableKind.Shopkeeper,
                "blacksmith", "حدّاد القرية", "Village Blacksmith"),
            ["blacksmith"] = new(WorldInteractable.InteractableKind.Shopkeeper,
                "blacksmith", "حدّاد الحامية", "Garrison Blacksmith"),
            ["inn"] = new(WorldInteractable.InteractableKind.InnRest),
            ["warmhouse"] = new(WorldInteractable.InteractableKind.InnRest),
            ["stall"] = new(WorldInteractable.InteractableKind.Shopkeeper,
                "trader", "تاجر السوق", "Market Trader"),
            ["market"] = new(WorldInteractable.InteractableKind.Shopkeeper,
                "trader", "تاجر السوق", "Market Trader"),
            ["reed_market"] = new(WorldInteractable.InteractableKind.Shopkeeper,
                "trader", "تاجر سوق القصب", "Reed Market Trader"),
            ["supply"] = new(WorldInteractable.InteractableKind.Shopkeeper,
                "trader", "مموّن القرية", "Village Quartermaster"),
            ["watchpost"] = new(WorldInteractable.InteractableKind.QuestBoard),
            ["guardhouse"] = new(WorldInteractable.InteractableKind.QuestBoard),
            ["lantern_post"] = new(WorldInteractable.InteractableKind.QuestBoard)
        };

    private static readonly IReadOnlyDictionary<string, string> RegionalContracts =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["verdant_reach"] = "quest.settlement.verdant.rift_bounty",
            ["ember_scar"] = "quest.settlement.ember.ash_hunters",
            ["frostveil"] = "quest.settlement.frost.whiteout",
            ["drowned_mire"] = "quest.settlement.mire.lantern_patrol",
            ["hollow_citadel"] = "quest.settlement.citadel.last_guard"
        };

    private const string SettlementPrefix = "EOTR_SETTLEMENT_";
    public static bool HasRegionalContract(string regionId) =>
        RegionalContracts.ContainsKey(GameCatalog.NormalizeRegionId(regionId));

    public static string RegionalContractId(string regionId) =>
        RegionalContracts.GetValueOrDefault(GameCatalog.NormalizeRegionId(regionId), "");


    public static bool ValidateCatalog(out string failure)
    {
        failure = "";
        if (ServiceRules.Count != 19 ||
            ServiceRules.Values.Any(rule => rule.Kind == WorldInteractable.InteractableKind.RegionGate))
        {
            failure = "The settlement service map must cover all nineteen original building types.";
            return false;
        }

        foreach (RegionDefinition region in GameCatalog.Regions)
        {
            if (!RegionalContracts.TryGetValue(region.Id, out string? questId) ||
                !GameCatalog.Quests.TryGetValue(questId, out QuestDefinition? quest) ||
                quest.Objectives.Count != 1 ||
                quest.Objectives[0].SignalId != "combat.enemy_defeated.region." + region.Id)
            {
                failure = $"Settlement contract is missing or mismatched for '{region.Id}'.";
                return false;
            }
        }

        string[] requiredKinds =
        [
            "home", "herbalist", "workshop", "inn", "stall", "watchpost",
            "smithy", "supply", "warmhouse", "fishery", "stilt_home",
            "reed_market", "netmaker", "apothecary", "lantern_post",
            "ruined_home", "blacksmith", "guardhouse", "market"
        ];
        if (!requiredKinds.All(ServiceRules.ContainsKey))
        {
            failure = "One or more Blender settlement building kinds have no gameplay service.";
            return false;
        }

        return true;
    }

    public static int Compose(Node3D regionRoot, string regionId)
    {
        if (!ValidateCatalog(out string catalogueFailure))
        {
            GD.PushError("[EOTR][SETTLEMENT] Service catalogue rejected: " + catalogueFailure);
            return -1;
        }

        string normalizedRegion = GameCatalog.NormalizeRegionId(regionId);
        if (!RegionalContracts.TryGetValue(normalizedRegion, out string? questId) ||
            string.IsNullOrWhiteSpace(questId))
            return -1;

        Node3D? artRoot = regionRoot.GetNodeOrNull<Node3D>("OriginalRegionArt");
        if (artRoot is null)
        {
            GD.PushError($"[EOTR][SETTLEMENT] Original art root missing for '{normalizedRegion}'.");
            return -1;
        }

        MeshInstance3D[] buildings = FindDescendants<MeshInstance3D>(artRoot)
            .Where(mesh => mesh.Name.ToString().StartsWith(SettlementPrefix, StringComparison.Ordinal))
            .OrderBy(mesh => mesh.Name.ToString(), StringComparer.Ordinal)
            .ToArray();

        if (buildings.Length != 6 ||
            buildings.Select(mesh => mesh.Name.ToString()).Distinct(StringComparer.Ordinal).Count() != 6)
        {
            GD.PushError($"[EOTR][SETTLEMENT] Region '{normalizedRegion}' must import six unique original service buildings; found {buildings.Length}.");
            return -1;
        }

        var created = new List<Node>(buildings.Length);
        foreach (MeshInstance3D building in buildings)
        {
            string buildingName = building.Name.ToString();
            string kind = buildingName.Split('_').Last().ToLowerInvariant();
            if (!ServiceRules.TryGetValue(kind, out ServiceRule? rule))
            {
                Fail($"Unknown original building kind '{kind}' in '{buildingName}'.", created);
                return -1;
            }

            Vector3 front = building.GlobalBasis.Z;
            front.Y = 0;
            if (front.LengthSquared() < .01f)
                front = Vector3.Back;
            front = front.Normalized();

            // Blender leaves a clear approach in front of each door. Use the
            // imported building transform rather than a second hand-authored map.
            Vector3 requested = building.GlobalPosition + front * 4.2f;
            Vector3 position = ResolveGroundPosition(regionRoot, requested);

            string suffix = buildingName[SettlementPrefix.Length..].ToLowerInvariant()
                .Replace('_', '.');
            var interactable = new WorldInteractable
            {
                Name = "SettlementService_" + suffix.Replace('.', '_'),
                Identifier = "settlement." + normalizedRegion + "." + suffix,
                Kind = rule.Kind,
                Position = position,
                CollisionLayer = 1,
                CollisionMask = 1,
                ShopkeeperRoleId = string.IsNullOrWhiteSpace(rule.ShopRole) ? "trader" : rule.ShopRole,
                ShopkeeperNameArabic = string.IsNullOrWhiteSpace(rule.NameArabic) ? "خدمة القرية" : rule.NameArabic,
                ShopkeeperNameEnglish = string.IsNullOrWhiteSpace(rule.NameEnglish) ? "Settlement Service" : rule.NameEnglish,
                QuestId = rule.Kind == WorldInteractable.InteractableKind.QuestBoard ? questId : ""
            };

            if (rule.Kind == WorldInteractable.InteractableKind.Campfire)
            {
                interactable.CampfireHealthRestore = 42;
                interactable.CampfireEnergyRestore = 45;
                interactable.CampfireStaminaRestore = 50;
            }

            interactable.AddChild(new CollisionShape3D
            {
                Name = "SettlementServiceInteractionRadius",
                Position = new Vector3(0, .95f, 0),
                Shape = new SphereShape3D { Radius = 1.65f }
            });
            AddServiceMarker(interactable, rule.Kind);
            regionRoot.AddChild(interactable);
            created.Add(interactable);
        }

        if (created.Count != 6)
        {
            Fail($"Region '{normalizedRegion}' composed {created.Count} of six required settlement services.", created);
            return -1;
        }

        GD.Print($"[EOTR][SETTLEMENT] Region '{normalizedRegion}' connected {created.Count} original buildings to working services and its regional contract board.");
        return created.Count;
    }

    private static Vector3 ResolveGroundPosition(Node3D regionRoot, Vector3 requested)
    {
        if (regionRoot.GetWorld3D() is null)
            return requested;

        var query = PhysicsRayQueryParameters3D.Create(
            requested + Vector3.Up * 24f,
            requested - Vector3.Up * 28f,
            collisionMask: 1);
        query.CollideWithAreas = false;
        query.CollideWithBodies = true;

        Godot.Collections.Dictionary hit = regionRoot.GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (!hit.TryGetValue("position", out Variant positionValue))
            return requested;

        Vector3 ground = positionValue.AsVector3();
        return new Vector3(requested.X, ground.Y + .04f, requested.Z);
    }

    private static void AddServiceMarker(
        WorldInteractable parent, WorldInteractable.InteractableKind kind)
    {
        Color color = kind switch
        {
            WorldInteractable.InteractableKind.CraftingStation => new Color(1f, .42f, .12f),
            WorldInteractable.InteractableKind.Shopkeeper => new Color(.32f, .82f, .62f),
            WorldInteractable.InteractableKind.InnRest or WorldInteractable.InteractableKind.Campfire =>
                new Color(1f, .68f, .22f),
            WorldInteractable.InteractableKind.QuestBoard => new Color(.32f, .72f, 1f),
            _ => new Color(.68f, .78f, .86f)
        };
        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Metallic = .32f,
            Roughness = .26f,
            EmissionEnabled = true,
            Emission = color.Darkened(.38f),
            EmissionEnergyMultiplier = .52f
        };

        if (kind == WorldInteractable.InteractableKind.QuestBoard)
        {
            parent.AddChild(new MeshInstance3D
            {
                Name = "SettlementContractBoard",
                Mesh = new BoxMesh { Size = new Vector3(.92f, 1.05f, .14f) },
                Position = new Vector3(0, 1.45f, .16f),
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On
            });
            foreach (float x in new[] { -.40f, .40f })
            {
                parent.AddChild(new MeshInstance3D
                {
                    Name = "SettlementBoardPin",
                    Mesh = new SphereMesh { Radius = .07f, Height = .14f, RadialSegments = 8, Rings = 4 },
                    Position = new Vector3(x, 1.72f, .245f),
                    MaterialOverride = material
                });
            }
        }
        else if (kind == WorldInteractable.InteractableKind.CraftingStation)
        {
            parent.AddChild(new MeshInstance3D
            {
                Name = "SettlementCraftingAnvilMarker",
                Mesh = new BoxMesh { Size = new Vector3(.66f, .30f, .42f) },
                Position = new Vector3(0, .58f, .12f),
                MaterialOverride = material
            });
        }
        else
        {
            parent.AddChild(new MeshInstance3D
            {
                Name = "SettlementServiceBeacon",
                Mesh = new SphereMesh { Radius = .20f, Height = .40f, RadialSegments = 12, Rings = 6 },
                Position = new Vector3(0, 2.05f, .12f),
                MaterialOverride = material
            });
            parent.AddChild(new MeshInstance3D
            {
                Name = "SettlementServicePlinth",
                Mesh = new CylinderMesh { TopRadius = .24f, BottomRadius = .34f, Height = .16f, RadialSegments = 10, Rings = 1 },
                Position = new Vector3(0, .09f, .12f),
                MaterialOverride = material
            });
        }
    }

    private static void Fail(string reason, IEnumerable<Node> created)
    {
        foreach (Node node in created)
        {
            if (GodotObject.IsInstanceValid(node))
                node.QueueFree();
        }
        GD.PushError("[EOTR][SETTLEMENT] " + reason);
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
