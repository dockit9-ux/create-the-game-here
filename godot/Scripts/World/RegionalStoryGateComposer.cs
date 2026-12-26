using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

/// <summary>
/// Connects the Hollow Citadel's persistent, story-locked Void Vault entry to
/// the original authored Blender PBR portal and separately hinged door leaf.
/// Runtime owns only placement, collision, interaction, animation and persistence;
/// it never substitutes primitive geometry when an authored import is missing.
/// </summary>
public static class RegionalStoryGateComposer
{
    public const string VaultDoorId = "door.citadel.void_vault_seal";
    public const string VaultSealKeyId = "item.vault_seal_key";
    public const float VaultDoorWidth = 2.04f;
    public const float VaultDoorHeight = 2.88f;

    public const string FrameAssetPath =
        "res://art/props/EOTR_HollowCitadel_AAA_VoidVaultGateFrame.fbx";
    public const string LeafAssetPath =
        "res://art/props/EOTR_HollowCitadel_AAA_VoidVaultGateLeaf.fbx";

    public static bool HasOriginalArtAssets =>
        ResourceLoader.Exists(FrameAssetPath, "PackedScene") &&
        ResourceLoader.Exists(LeafAssetPath, "PackedScene");

    public static bool HasOriginalBlenderGeometry(Node? root)
    {
        if (root is null || !GodotObject.IsInstanceValid(root) ||
            !root.HasMeta("eotr_story_gate_original_geometry") ||
            !root.GetMeta("eotr_story_gate_original_geometry").AsBool())
            return false;

        int joinedMeshCount = 0;
        int materialSurfaceCount = 0;
        foreach (MeshInstance3D mesh in DescendantMeshes(root))
        {
            if (mesh.Mesh is null || !mesh.Visible)
                continue;
            joinedMeshCount++;
            materialSurfaceCount += mesh.Mesh.GetSurfaceCount();
        }

        return joinedMeshCount == 1 && materialSurfaceCount >= 4;
    }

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

        PackedScene? framePacked = GD.Load<PackedScene>(FrameAssetPath);
        PackedScene? leafPacked = GD.Load<PackedScene>(LeafAssetPath);
        if (framePacked is null || leafPacked is null)
        {
            framePacked?.Dispose();
            leafPacked?.Dispose();
            GD.PushError(
                $"[EOTR][STORY_GATE] Required original Blender assets are missing. " +
                $"Frame='{FrameAssetPath}' loaded={framePacked is not null}; " +
                $"leaf='{LeafAssetPath}' loaded={leafPacked is not null}. " +
                "The game will not replace them with primitive placeholders.");
            return null;
        }

        Node? frameNode = null;
        Node? leafNode = null;
        try
        {
            frameNode = framePacked.Instantiate();
            leafNode = leafPacked.Instantiate();
        }
        finally
        {
            // The gate assembly owns the live frame/leaf nodes; only the temporary
            // PackedScene wrappers are released here. This executes on every
            // success/failure path, including an exception during either clone.
            framePacked.Dispose();
            leafPacked.Dispose();
        }

        if (frameNode is not Node3D frameVisual ||
            leafNode is not Node3D leafVisual ||
            !HasOriginalBlenderGeometry(frameVisual) ||
            !HasOriginalBlenderGeometry(leafVisual))
        {
            if (GodotObject.IsInstanceValid(frameNode))
                frameNode.QueueFree();
            if (GodotObject.IsInstanceValid(leafNode))
                leafNode.QueueFree();
            GD.PushError(
                "[EOTR][STORY_GATE] Imported Void Vault gate FBXs did not retain " +
                "their authored one-mesh PBR geometry/import metadata.");
            return null;
        }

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

        frameVisual.Name = "VoidVaultAuthoredFrame";
        frameVisual.Position = Vector3.Zero;
        assembly.AddChild(frameVisual);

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
        door.SetMeta("eotr_story_gate_hinged_leaf", true);
        door.AddChild(new CollisionShape3D
        {
            Name = "VoidVaultDoorCollision",
            Position = new Vector3(VaultDoorWidth * .5f, VaultDoorHeight * .5f, 0f),
            Shape = new BoxShape3D
            {
                Size = new Vector3(VaultDoorWidth, VaultDoorHeight, .20f)
            }
        });

        leafVisual.Name = "VoidVaultAuthoredLeafVisual";
        leafVisual.Position = Vector3.Zero;
        door.AddChild(leafVisual);

        assembly.AddChild(door);
        AddPortalFrameColliders(assembly);
        parent.AddChild(assembly);
        GD.Print(
            "[EOTR][STORY_GATE] Original Blender PBR portal frame and hinged leaf " +
            "loaded; runtime collision, seal key, door animation and saved state attached.");
        return door;
    }

    private static void AddPortalFrameColliders(Node3D assembly)
    {
        var frameBody = new StaticBody3D
        {
            Name = "VoidVaultFrameCollision",
            CollisionLayer = 1u,
            CollisionMask = 0u
        };

        AddPortalFrameCollider(
            frameBody, "VoidVaultFrame_LeftJambCollider",
            new Vector3(.34f, 3.04f, .52f),
            new Vector3(-1.17f, 1.52f, 0f));
        AddPortalFrameCollider(
            frameBody, "VoidVaultFrame_RightJambCollider",
            new Vector3(.34f, 3.04f, .52f),
            new Vector3(1.17f, 1.52f, 0f));
        AddPortalFrameCollider(
            frameBody, "VoidVaultFrame_LintelCollider",
            new Vector3(2.80f, .34f, .62f),
            new Vector3(0f, 3.10f, 0f));

        assembly.AddChild(frameBody);
    }

    private static void AddPortalFrameCollider(
        StaticBody3D body, string name, Vector3 size, Vector3 position)
    {
        body.AddChild(new CollisionShape3D
        {
            Name = name,
            Position = position,
            Shape = new BoxShape3D { Size = size }
        });
    }

    private static IEnumerable<MeshInstance3D> DescendantMeshes(Node root)
    {
        if (root is MeshInstance3D mesh)
            yield return mesh;

        foreach (Node child in root.GetChildren())
        {
            foreach (MeshInstance3D descendant in DescendantMeshes(child))
                yield return descendant;
        }
    }
}
