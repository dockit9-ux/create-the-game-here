using Godot;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

public partial class WorldLocationTrigger : Area3D
{
    [Export] public string LocationId { get; set; } = "";
    private bool _fired;

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 1;
        BodyEntered += OnBodyEntered;
        if (WorldService.Instance.DiscoveredLocations.Contains(LocationId))
            _fired = true;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_fired || !body.IsInGroup("player")) return;
        _fired = WorldService.Instance.DiscoverLocation(LocationId);
    }
}
