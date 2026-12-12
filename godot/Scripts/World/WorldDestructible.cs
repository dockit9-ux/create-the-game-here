using Godot;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

public partial class WorldDestructible : StaticBody3D
{
    [Export] public string PersistentId { get; set; } = "";
    [Export] public float MaximumHealth { get; set; } = 35;
    [Export] public string DropItemId { get; set; } = "item.iron_ore";
    [Export] public int DropQuantity { get; set; } = 1;
    private float _health;

    public override void _Ready()
    {
        CollisionLayer = 4;
        CollisionMask = 1;
        _health = MaximumHealth;
        AddToGroup("destructibles");
        if (WorldPersistentState.Instance.IsObjectDestroyed(PersistentId))
            DisableObject();
    }

    public bool ApplyDamage(float amount)
    {
        if (amount <= 0 || _health <= 0) return false;
        _health = Math.Max(0, _health - amount);
        if (_health > 0) return true;
        if (InventoryService.Instance.AddItem(DropItemId, Math.Max(1, DropQuantity)))
        {
            WorldPersistentState.Instance.MarkObjectDestroyed(PersistentId);
            WorldService.Instance.RecordResourceGathered(DropItemId, Math.Max(1, DropQuantity));
            DisableObject();
            return true;
        }
        // Keep the object alive and retryable if the inventory is full.
        _health = 1;
        return false;
    }

    private void DisableObject()
    {
        CollisionShape3D? collision = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
        if (collision is not null) collision.Disabled = true;
        foreach (Node child in GetChildren())
            if (child is MeshInstance3D mesh) mesh.Visible = false;
    }
}
