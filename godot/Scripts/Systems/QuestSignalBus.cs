using System;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Godot port of Unity's static QuestSignalBus event bridge.
/// Publishers remain independent of QuestService; the service subscribes once
/// and records signals even when no matching quest has been accepted yet.
/// </summary>
public static class QuestSignalBus
{
    public static event Action<string, int>? SignalPublished;

    public static void Publish(string signalId, int amount = 1)
    {
        if (string.IsNullOrWhiteSpace(signalId) || amount <= 0)
            return;

        SignalPublished?.Invoke(signalId, amount);
    }
}
