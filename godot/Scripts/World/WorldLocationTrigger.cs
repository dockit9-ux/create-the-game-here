using Godot;
using EchoesOfTheRift.Systems;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.World;

public partial class WorldLocationTrigger : Area3D
{
    [Export] public string LocationId { get; set; } = "";
    private bool _fired;

    /// <summary>Runtime configuration counterpart of Unity WorldMapDiscoveryTrigger.Configure.</summary>
    public void Configure(MapLocationDefinition? location) =>
        Configure(location, WorldService.Instance);

    /// <summary>
    /// Godot equivalent of Unity WorldMapDiscoveryTrigger.Configure(definition, discovery).
    /// The service parameter keeps the trigger independently testable and lets region
    /// builders bind it before the autoload scene becomes the active context.
    /// </summary>
    public void Configure(MapLocationDefinition? location, WorldService? discoveryService)
    {
        LocationId = location?.Id ?? "";
        WorldService service = discoveryService ?? WorldService.Instance;
        _fired = service.IsLocationDiscovered(LocationId);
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
