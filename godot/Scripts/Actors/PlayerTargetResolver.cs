using Godot;

namespace EchoesOfTheRift.Actors;

/// <summary>
/// Godot C# port of Unity PlayerTargetResolver. Enemy and boss actors share one
/// rate-limited player lookup instead of independently scanning the scene tree.
/// </summary>
public static class PlayerTargetResolver
{
    public const double LookupRetrySeconds = .75;
    private static PlayerCharacter? _cachedPlayer;
    private static ulong _nextLookupAtMilliseconds;

    public static PlayerCharacter? Resolve(SceneTree tree)
    {
        if (_cachedPlayer is not null && GodotObject.IsInstanceValid(_cachedPlayer) &&
            _cachedPlayer.IsInsideTree() && GameIsAlive())
            return _cachedPlayer;

        _cachedPlayer = null;
        ulong now = Time.GetTicksMsec();
        if (now < _nextLookupAtMilliseconds)
            return null;

        _nextLookupAtMilliseconds = now + (ulong)(LookupRetrySeconds * 1000);
        PlayerCharacter? candidate = tree.GetFirstNodeInGroup("player") as PlayerCharacter;
        if (candidate is not null && GodotObject.IsInstanceValid(candidate) &&
            candidate.IsInsideTree() && GameIsAlive())
            _cachedPlayer = candidate;

        return _cachedPlayer;
    }

    public static void Invalidate(PlayerCharacter? stalePlayer)
    {
        if (stalePlayer is null || _cachedPlayer != stalePlayer)
            return;

        _cachedPlayer = null;
        _nextLookupAtMilliseconds = Time.GetTicksMsec() +
            (ulong)(LookupRetrySeconds * 1000);
    }

    public static void Reset()
    {
        _cachedPlayer = null;
        _nextLookupAtMilliseconds = 0;
    }

    private static bool GameIsAlive() =>
        GameStateIsAvailable() && EchoesOfTheRift.Core.GameState.Instance.Health > 0;

    private static bool GameStateIsAvailable() =>
        EchoesOfTheRift.Core.GameState.Instance is not null;
}
