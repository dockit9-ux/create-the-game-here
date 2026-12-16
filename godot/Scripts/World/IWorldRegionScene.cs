namespace EchoesOfTheRift.World;

/// <summary>
/// Contract for an authored region root. A region can be promoted into the live
/// world only after its required original assets and collision have finished loading.
/// </summary>
public interface IWorldRegionScene
{
    bool EnvironmentReady { get; }
    string EnvironmentLoadFailure { get; }
}
