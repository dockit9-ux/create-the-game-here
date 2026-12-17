using Godot;

namespace EchoesOfTheRift.World;

/// <summary>
/// Main-thread contract for region actors whose simulation/visibility is
/// distance-budgeted by RegionActorStreamingManager.
/// </summary>
public interface IRegionStreamable
{
    Vector3 StreamWorldPosition { get; }
    bool KeepStreamActive { get; }
    void SetStreamingState(bool visible, bool simulationEnabled);
}
