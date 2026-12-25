using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

/// <summary>
/// Composes the Hollow Citadel's story-locked Void Vault entry gate. The original
/// Blender room remains authoritative for architecture; this file adds only the
/// animated interaction prop and its frame details. The gate is parented outside
/// the imported NavigationRegion source so its closed collision can be removed at
/// runtime without permanently disconnecting the vault floor from the baked map.
/// </summary>
public static class RegionalStoryGateComposer
{
    public const string VaultDoorId = "door.citadel.void_vault_seal";
    public const string VaultSealKeyId = "item.vault_seal_key";
    public const float VaultDoorWidth = 2.04f;
    public const float VaultDoorHeight = 2.88f;

    public static WorldInteractable? Attach(Node3D parent, string regionId)
    {
        ArgumentNullException.ThrowIfNull(parent);
        if (!GodotObject.IsInstanceValid(parent) ||
            GameCatalog.NormalizeRegionId(regionId) != "hollow_citadel")
            return null;

        Node3D? existingAssembly = parent.GetNodeOrNull<Node3D>("EOTR_VoidVaultStoryGate");
        if (existingAssembly?.GetNodeOrNull<WorldInteractable>("VoidVaultSealDoor") is
            WorldInteractable existing && GodotObject.IsInstanceValid(existing))
            return existing;

        const float sourceX = 7f;
        const float sourceY = -14f;
        const float roomDepth = 7.4f;
        float floor = WorldBuilder.RegionalTerrainHeight(
            "hollow_citadel", sourceX, sourceY) + .46f;
        float frontZ = -sourceY + roomDepth * .45f;

        var assembly = new Node3D
        {
            Name = "EOTR_VoidVaultStoryGate",
            Position = new Vector3(sourceX, floor, frontZ)
        };

        var voidstone = new StandardMaterial3D
        {
            AlbedoColor = new Color(.055f, .032f, .095f),
            Metallic = .72f,
            Roughness = .34f
        };
        var silver = new StandardMaterial3D
        {
            AlbedoColor = new Color(.46f, .39f, .62f),
            Metallic = .91f,
            Roughness = .24f
        };
        var riftGlass = new StandardMaterial3D
        {
            AlbedoColor = new Color(.24f, .055f, .40f),
            Metallic = .48f,
            Roughness = .20f,
            EmissionEnabled = true,
            Emission = new Color(.48f, .10f, .92f),
            EmissionEnergyMultiplier = .9f
        };
        var sealGlow = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(.64f, .24f, 1f),
            EmissionEnabled = true,
            Emission = new Color(.56f, .12f, 1f),
            EmissionEnergyMultiplier = 2.2f
        };

        // Carved portal frame: static decorative side posts and lintel remain in place
        // when the animated leaf swings open.
        AddBox(assembly, "VoidVaultFrame_Left",
            new Vector3(.24f, 3.12f, .38f),
            new Vector3(-VaultDoorWidth * .5f - .13f, 1.56f, 0f), voidstone);
        AddBox(assembly, "VoidVaultFrame_Right",
            new Vector3(.24f, 3.12f, .38f),
            new Vector3(VaultDoorWidth * .5f + .13f, 1.56f, 0f), voidstone);
        AddBox(assembly, "VoidVaultFrame_Lintel",
            new Vector3(VaultDoorWidth + .50f, .28f, .44f),
            new Vector3(0f, 3.08f, 0f), silver);
        AddBox(assembly, "VoidVaultFrame_Threshold",
            new Vector3(VaultDoorWidth + .30f, .12f, .54f),
            new Vector3(0f, .04f, .03f), silver);

        var door = new WorldInteractable
        {
            Name = "VoidVaultSealDoor",
            Kind = WorldInteractable.InteractableKind.LockedDoor,
            Position = new Vector3(-VaultDoorWidth * .5f, 0f, 0f),
            DoorOpenDuration = 1.05f,
            DoorSwingDegrees = -96f
        };
        door.ConfigurePersistentDoor(VaultDoorId, VaultSealKeyId);
        door.AddToGroup("regional_story_gate");
        door.SetMeta("eotr_story_gate", "void_vault");
        door.AddChild(new CollisionShape3D
        {
            Name = "VoidVaultDoorCollision",
            Position = new Vector3(VaultDoorWidth * .5f, VaultDoorHeight * .5f, 0f),
            Shape = new BoxShape3D
            {
                Size = new Vector3(VaultDoorWidth, VaultDoorHeight, .20f)
            }
        });
        AddBox(door, "VoidVaultDoor_ObsidianLeaf",
            new Vector3(VaultDoorWidth, VaultDoorHeight, .16f),
            new Vector3(VaultDoorWidth * .5f, VaultDoorHeight * .5f, 0f), voidstone);
        AddBox(door, "VoidVaultDoor_SilverBorder_Top",
            new Vector3(VaultDoorWidth - .12f, .095f, .055f),
            new Vector3(VaultDoorWidth * .5f, VaultDoorHeight - .12f, .11f), silver);
        AddBox(door, "VoidVaultDoor_SilverBorder_Bottom",
            new Vector3(VaultDoorWidth - .12f, .095f, .055f),
            new Vector3(VaultDoorWidth * .5f, .12f, .11f), silver);
        AddBox(door, "VoidVaultDoor_SilverBorder_Left",
            new Vector3(.09f, VaultDoorHeight - .20f, .055f),
            new Vector3(.10f, VaultDoorHeight * .5f, .11f), silver);
        AddBox(door, "VoidVaultDoor_SilverBorder_Right",
            new Vector3(.09f, VaultDoorHeight - .20f, .055f),
            new Vector3(VaultDoorWidth - .10f, VaultDoorHeight * .5f, .11f), silver);
        AddBox(door, "VoidVaultDoor_RiftInlay",
            new Vector3(.16f, 1.52f, .075f),
            new Vector3(VaultDoorWidth * .5f, 1.72f, .12f), riftGlass);

        var sigil = new MeshInstance3D
        {
            Name = "VoidVaultDoor_SealSigil",
            Mesh = new TorusMesh
            {
                InnerRadius = .27f,
                OuterRadius = .34f,
                Rings = 40,
                RingSegments = 12
            },
            Position = new Vector3(VaultDoorWidth * .5f, 1.72f, .17f),
            RotationDegrees = new Vector3(90f, 0f, 0f),
            MaterialOverride = sealGlow,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        door.AddChild(sigil);
        AddBox(door, "VoidVaultDoor_KeySlot",
            new Vector3(.07f, .22f, .035f),
            new Vector3(VaultDoorWidth * .5f, 1.72f, .205f), silver);

        assembly.AddChild(door);
        parent.AddChild(assembly);
        return door;
    }

    private static void AddBox(
        Node parent, string name, Vector3 size, Vector3 position, Material material)
    {
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = new BoxMesh { Size = size },
            Position = position,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On
        });
    }
}
