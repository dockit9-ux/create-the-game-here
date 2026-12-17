using Godot;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// Port of Unity DestructibleWorldObject. Damage is applied by the player's normal
/// attack windows; destruction is persistent and creates the original-style pickup
/// as a separate interactable. The pickup is not granted until the player collects it.
/// </summary>
public partial class WorldDestructible : StaticBody3D, IDamageable
{
    [Export] public string PersistentId { get; set; } = "";
    [Export(PropertyHint.Range, "1,10000,1")] public float MaximumHealth { get; set; } = 35;
    [Export] public string LootItemId { get; set; } = "item.iron_ore";
    [Export] public string LootNameArabic { get; set; } = "خام";
    [Export] public string LootNameEnglish { get; set; } = "Ore";
    [Export(PropertyHint.Range, "1,99,1")] public int LootQuantity { get; set; } = 1;

    private float _health;
    private bool _broken;
    private bool _dropSpawned;

    /// <summary>Unity DestructibleWorldObject.Configure equivalent for runtime-authored props.</summary>
    public void Configure(
        string itemId,
        string arabicName,
        string englishName,
        int quantity,
        string? stableId = null)
    {
        LootItemId = itemId ?? "";
        LootNameArabic = arabicName ?? "مورد";
        LootNameEnglish = englishName ?? "Resource";
        LootQuantity = Math.Clamp(quantity, 1, 99);
        if (!string.IsNullOrWhiteSpace(stableId))
            PersistentId = stableId.Trim();
        _health = Math.Max(1f, float.IsFinite(MaximumHealth) ? MaximumHealth : 35f);
    }

    public float CurrentHealth => _health;
    public bool IsBroken => _broken;
    public bool IsAlive => !_broken && _health > 0;

    public void ReceiveDamage(DamageInfo damage)
    {
        if (!IsAlive || damage.Amount <= 0) return;
        ApplyDamage(damage.Amount, damage.ResolveSourcePosition(this));
    }

    public override void _Ready()
    {
        CollisionLayer = 4;
        CollisionMask = 1;
        MaximumHealth = float.IsFinite(MaximumHealth)
            ? Math.Max(1f, MaximumHealth)
            : 35f;
        LootQuantity = Math.Clamp(LootQuantity, 1, 99);
        _health = MaximumHealth;
        AddToGroup("destructibles");

        if (WorldPersistentState.Instance.IsObjectDestroyed(PersistentId))
        {
            _broken = true;
            DisableObject();
            EnsurePendingDrop();
        }
    }

    public bool ApplyDamage(float amount, Vector3 sourcePosition = default)
    {
        if (_broken || amount <= 0) return false;
        _health = Math.Max(0, _health - amount);
        if (_health > 0) return true;

        _broken = true;
        DisableObject();
        if (!string.IsNullOrWhiteSpace(PersistentId))
            WorldPersistentState.Instance.MarkObjectDestroyed(PersistentId);
        WorldService.Instance.RecordObjectDestroyed();
        EnsurePendingDrop();

        // Match Unity's checkpoint-on-destruction behavior. The separately collected
        // pickup has its own persistent ID and commits again when gathered.
        if (!SaveService.Instance.SaveSlot(SaveService.Instance.ActiveSlot))
            GD.PushWarning($"Destroyed object '{PersistentId}' could not be checkpointed.");
        return true;
    }

    private void EnsurePendingDrop()
    {
        if (_dropSpawned || string.IsNullOrWhiteSpace(LootItemId)) return;
        string dropId = string.IsNullOrWhiteSpace(PersistentId) ? "" : PersistentId + ".drop";
        bool persistentDrop = !string.IsNullOrWhiteSpace(dropId);
        if (persistentDrop && WorldPersistentState.Instance.IsWorldDropCollected(dropId))
        {
            _dropSpawned = true;
            return;
        }

        // Unity's source component creates a primitive sphere pickup (scale 0.48)
        // and attaches ResourceNodeInteractable. This is a runtime gameplay object,
        // not a replacement for any authored Blender/FBX production asset.
        var pickup = new WorldInteractable
        {
            Name = "DroppedResource_" + LootNameEnglish.Replace(' ', '_'),
            Kind = WorldInteractable.InteractableKind.Resource,
            Identifier = dropId,
            ItemId = GameCatalog.NormalizeItemId(LootItemId),
            ItemQuantity = Math.Max(1, LootQuantity),
            ResourceNameArabic = LootNameArabic,
            ResourceNameEnglish = LootNameEnglish,
            ResourceRespawnSeconds = 150,
            PersistentWorldDrop = persistentDrop,
            CollisionLayer = 1,
            CollisionMask = 0
        };

        var collision = new CollisionShape3D
        {
            Name = "CollisionShape3D",
            Shape = new SphereShape3D { Radius = .24f }
        };
        pickup.AddChild(collision);

        var visual = new MeshInstance3D
        {
            Name = "PickupVisual",
            Mesh = new SphereMesh { Radius = .24f, Height = .48f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(.58f, .78f, .92f),
                Metallic = .38f,
                Roughness = .28f,
                EmissionEnabled = true,
                Emission = new Color(.08f, .18f, .24f),
                EmissionEnergyMultiplier = .35f
            }
        };
        pickup.AddChild(visual);

        Node parent = GetTree().CurrentScene ?? GetParent() ?? GetTree().Root;
        parent.AddChild(pickup);
        // Set the world transform only after the node enters the tree.
        // GlobalPosition access before that point emits a Godot engine warning.
        pickup.GlobalPosition = GlobalPosition + Vector3.Up * .45f;
        _dropSpawned = true;
    }

    private void DisableObject()
    {
        foreach (CollisionShape3D collision in FindDescendants<CollisionShape3D>(this))
            collision.Disabled = true;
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
