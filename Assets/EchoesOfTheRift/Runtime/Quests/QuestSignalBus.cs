using System;

namespace EchoesOfTheRift.Quests
{
    /// <summary>Small event bridge between gameplay events and active quest objectives.</summary>
    public static class QuestSignalBus
    {
        public static event Action<string, int> SignalPublished;

        public static void Publish(string signalId, int amount = 1)
        {
            if (string.IsNullOrWhiteSpace(signalId) || amount <= 0) return;
            SignalPublished?.Invoke(signalId, amount);
        }
    }
}