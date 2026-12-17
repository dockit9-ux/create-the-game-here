using Godot;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public partial class WorldLocationTrigger : Area3D
{
    [Export] public string LocationId { get; set; } = "";
    private bool _fired;

    /// <summary>Runtime configuration counterpart of Unity WorldMapDiscoveryTrigger.Configure.</summary>
    public void Configure(MapLocationDefinition? location)
    {
        LocationId = location?.Id ?? "";
        _fired = WorldService.Instance.IsLocationDiscovered(LocationId);
    }

    public void Configure(string locationId)
    {
        LocationId = locationId?.Trim() ?? "";
        _fired = WorldService.Instance.IsLocationDiscovered(LocationId);
    }

    public bool DiscoverNow()
    {
        if (_fired || string.IsNullOrWhiteSpace(LocationId)) return false;
        _fired = WorldService.Instance.DiscoverLocation(LocationId) ||
            WorldService.Instance.IsLocationDiscovered(LocationId);
        return _fired;
    }

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 1;
        BodyEntered += OnBodyEntered;
        if (WorldService.Instance.IsLocationDiscovered(LocationId))
            _fired = true;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_fired || !body.IsInGroup("player")) return;
        DiscoverNow();
    }
}
