using System;
using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.Bosses
{
    [DisallowMultipleComponent]
    public sealed class BossProgression : MonoBehaviour
    {
        [SerializeField] private PlayerProgression progression;
        [SerializeField] private PlayerSaveController saveController;
        [SerializeField] private List<string> completedBossIds = new List<string>();
        public event Action<string> BossDefeated;
        public IReadOnlyList<string> CompletedBossIds => completedBossIds;

        private void Awake()
        {
            if (progression == null) progression = GetComponent<PlayerProgression>();
            if (saveController == null) saveController = GetComponent<PlayerSaveController>();
            if (completedBossIds == null) completedBossIds = new List<string>();
        }

        public bool IsBossDefeated(string bossId) =>
            !string.IsNullOrWhiteSpace(bossId) && completedBossIds.Contains(bossId);

        public bool MarkBossDefeated(string bossId, int experienceReward)
        {
            if (string.IsNullOrWhiteSpace(bossId) || IsBossDefeated(bossId)) return false;
            completedBossIds.Add(bossId);
            progression?.AddExperience(Mathf.Max(0, experienceReward));
            BossDefeated?.Invoke(bossId);

            // The event unlocks milestone transformations before the save snapshot is captured.
            if (saveController == null)
                saveController = GetComponent<PlayerSaveController>();
            if (saveController != null && !saveController.SaveNow(out string error))
                Debug.LogWarning("Boss milestone checkpoint failed for " + bossId + ": " + error, this);

            return true;
        }

        public void Capture(GameSaveData data)
        {
            if (data != null) data.completedBossIds = completedBossIds.ToArray();
        }

        public void Restore(GameSaveData data)
        {
            completedBossIds.Clear();
            if (data == null || data.completedBossIds == null) return;
            for (int index = 0; index < data.completedBossIds.Length; index++)
            {
                string id = data.completedBossIds[index];
                if (!string.IsNullOrWhiteSpace(id) && !completedBossIds.Contains(id))
                    completedBossIds.Add(id);
            }
        }
    }
}