using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.World;

/// <summary>
/// C# port of Unity RegionDiscoveryTrigger. Entering a region's authored trigger
/// discovers that region in the persistent world map without fabricating content
/// or bypassing the actual region gate/loading workflow.
/// </summary>
public partial class RegionDiscoveryTrigger : Area3D
{
    [Export] public string RegionId { get; set; } = "verdant_reach";
    [Export] public uint PlayerCollisionMask { get; set; } = 1;
    private bool _fired;

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = PlayerCollisionMask;
        BodyEntered += OnBodyEntered;
        _fired = WorldService.Instance.DiscoveredRegions.Contains(
            GameCatalog.NormalizeRegionId(RegionId));
    }

    /// <summary>Runtime configuration counterpart of Unity RegionDiscoveryTrigger.Configure.</summary>
    public void Configure(string regionId)
    {
        RegionId = GameCatalog.NormalizeRegionId(regionId);
        _fired = WorldService.Instance.IsRegionDiscovered(RegionId);
    }

    public bool DiscoverNow()
    {
        if (_fired || string.IsNullOrWhiteSpace(RegionId)) return false;
        _fired = WorldService.Instance.DiscoverRegion(RegionId) ||
            WorldService.Instance.IsRegionDiscovered(RegionId);
        return _fired;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_fired || !body.IsInGroup("player")) return;
        DiscoverNow();
    }
}
