using System;
using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.Quests
{
    [Serializable]
    public sealed class QuestProgressState
    {
        public string questId;
        public int[] objectiveProgress;
    }

    [DisallowMultipleComponent]
    public sealed class QuestLog : MonoBehaviour
    {
        [SerializeField] private QuestDefinition[] availableQuests;
        [SerializeField] private PlayerProgression progression;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private List<QuestProgressState> activeQuests =
            new List<QuestProgressState>();
        [SerializeField] private List<string> completedQuestIds = new List<string>();

        private string cachedObjectiveLine = string.Empty;

        public event Action ProgressChanged;
        public IReadOnlyList<QuestProgressState> ActiveQuests => activeQuests;
        public IReadOnlyList<string> CompletedQuestIds => completedQuestIds;
        public string CurrentObjectiveLine => cachedObjectiveLine;

        public string[] GetJournalLines()
        {
            var lines = new List<string>();
            for (int questIndex = 0; questIndex < activeQuests.Count; questIndex++)
            {
                QuestProgressState state = activeQuests[questIndex];
                if (state == null) continue;
                QuestDefinition definition = FindDefinition(state.questId);
                if (definition == null) continue;

                lines.Add(definition.DisplayTitle);
                lines.Add(definition.DisplayDescription);
                QuestObjectiveDefinition[] objectives = definition.Objectives;
                for (int objectiveIndex = 0; objectiveIndex < objectives.Length; objectiveIndex++)
                {
                    QuestObjectiveDefinition objective = objectives[objectiveIndex];
                    if (objective == null) continue;
                    int progress = state.objectiveProgress != null &&
                        objectiveIndex < state.objectiveProgress.Length
                        ? Mathf.Clamp(state.objectiveProgress[objectiveIndex], 0, objective.RequiredCount)
                        : 0;
                    lines.Add("• " + objective.DisplayDescription + " (" +
                        progress + "/" + objective.RequiredCount + ")");
                }
                lines.Add(string.Empty);
            }

            for (int index = 0; index < completedQuestIds.Count; index++)
            {
                QuestDefinition definition = FindDefinition(completedQuestIds[index]);
                if (definition == null) continue;
                lines.Add("✓ " + definition.DisplayTitle + " — " +
                    GameLocale.Text("مكتملة", "Completed"));
            }

            if (lines.Count == 0)
                lines.Add(GameLocale.Text("لا توجد مهام بعد. تحدث مع شخصيات العالم لقبول المهام.",
                    "No quests yet. Speak to the people of the world to accept quests."));
            return lines.ToArray();
        }

        private void Awake()
        {
            if (progression == null) progression = GetComponent<PlayerProgression>();
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
            if (activeQuests == null) activeQuests = new List<QuestProgressState>();
            if (completedQuestIds == null) completedQuestIds = new List<string>();
            RefreshObjectiveLine();
        }

        private void OnEnable()
        {
            QuestSignalBus.SignalPublished += HandleSignal;
        }

        private void OnDisable()
        {
            QuestSignalBus.SignalPublished -= HandleSignal;
        }

        public void Configure(QuestDefinition[] definitions, PlayerProgression playerProgression,
            PlayerInventory playerInventory = null)
        {
            availableQuests = definitions;
            progression = playerProgression;
            if (playerInventory != null) inventory = playerInventory;
            RefreshObjectiveLine();
        }

        public bool Accept(string questId)
        {
            QuestDefinition definition = FindDefinition(questId);
            if (definition == null || completedQuestIds.Contains(questId) ||
                FindActiveState(questId) != null)
                return false;

            QuestObjectiveDefinition[] objectives = definition.Objectives;
            if (objectives == null || objectives.Length == 0) return false;

            activeQuests.Add(new QuestProgressState
            {
                questId = questId,
                objectiveProgress = new int[objectives.Length]
            });
            RefreshObjectiveLine();
            ProgressChanged?.Invoke();
            return true;
        }

        public bool IsCompleted(string questId)
        {
            return completedQuestIds.Contains(questId);
        }

        public bool IsActive(string questId)
        {
            return FindActiveState(questId) != null;
        }

        public void Capture(GameSaveData data)
        {
            if (data == null) return;
            data.completedQuestIds = completedQuestIds.ToArray();
            var savedStates = new List<QuestProgressSaveData>(activeQuests.Count);

            for (int index = 0; index < activeQuests.Count; index++)
            {
                QuestProgressState state = activeQuests[index];
                if (state == null) continue;
                QuestDefinition definition = FindDefinition(state.questId);
                if (definition == null || definition.Objectives == null) continue;

                var savedObjectives = new List<QuestObjectiveProgressSaveData>();
                for (int objectiveIndex = 0; objectiveIndex < definition.Objectives.Length; objectiveIndex++)
                {
                    QuestObjectiveDefinition objective = definition.Objectives[objectiveIndex];
                    if (objective == null) continue;

                    int progress = state.objectiveProgress != null &&
                                   objectiveIndex < state.objectiveProgress.Length
                        ? state.objectiveProgress[objectiveIndex] : 0;

                    savedObjectives.Add(new QuestObjectiveProgressSaveData
                    {
                        objectiveId = objective.ObjectiveId,
                        progress = Mathf.Clamp(progress, 0, objective.RequiredCount)
                    });
                }

                savedStates.Add(new QuestProgressSaveData
                {
                    questId = state.questId,
                    objectives = savedObjectives.ToArray()
                });
            }

            data.activeQuestProgress = savedStates.ToArray();
        }

        public void Restore(GameSaveData data)
        {
            activeQuests.Clear();
            completedQuestIds.Clear();
            if (data == null)
            {
                RefreshObjectiveLine();
                return;
            }

            if (data.completedQuestIds != null)
            {
                for (int index = 0; index < data.completedQuestIds.Length; index++)
                {
                    string id = data.completedQuestIds[index];
                    if (FindDefinition(id) != null && !completedQuestIds.Contains(id))
                        completedQuestIds.Add(id);
                }
            }

            if (data.activeQuestProgress != null)
            {
                for (int index = 0; index < data.activeQuestProgress.Length; index++)
                {
                    QuestProgressSaveData saved = data.activeQuestProgress[index];
                    if (saved == null || string.IsNullOrWhiteSpace(saved.questId) ||
                        completedQuestIds.Contains(saved.questId) ||
                        FindActiveState(saved.questId) != null)
                        continue;

                    QuestDefinition definition = FindDefinition(saved.questId);
                    if (definition == null || definition.Objectives == null) continue;

                    var progress = new int[definition.Objectives.Length];
                    for (int objectiveIndex = 0; objectiveIndex < definition.Objectives.Length; objectiveIndex++)
                    {
                        QuestObjectiveDefinition objective = definition.Objectives[objectiveIndex];
                        if (objective == null) continue;
                        progress[objectiveIndex] = FindSavedProgress(
                            saved.objectives, objective.ObjectiveId, objective.RequiredCount);
                    }

                    activeQuests.Add(new QuestProgressState
                    {
                        questId = saved.questId,
                        objectiveProgress = progress
                    });
                }
            }

            RefreshObjectiveLine();
            ProgressChanged?.Invoke();
        }

        private void HandleSignal(string signalId, int amount)
        {
            for (int questIndex = activeQuests.Count - 1; questIndex >= 0; questIndex--)
            {
                QuestProgressState state = activeQuests[questIndex];
                QuestDefinition definition = FindDefinition(state.questId);
                if (definition == null || definition.Objectives == null) continue;

                for (int objectiveIndex = 0; objectiveIndex < definition.Objectives.Length; objectiveIndex++)
                {
                    QuestObjectiveDefinition objective = definition.Objectives[objectiveIndex];
                    if (objective == null || objective.SignalId != signalId) continue;
                    AddObjectiveProgress(state.questId, objective.ObjectiveId, amount);
                    break;
                }
            }
        }

        private bool AddObjectiveProgress(string questId, string objectiveId, int amount)
        {
            if (amount <= 0) return false;
            QuestDefinition definition = FindDefinition(questId);
            QuestProgressState state = FindActiveState(questId);
            if (definition == null || state == null || definition.Objectives == null) return false;

            for (int index = 0; index < definition.Objectives.Length; index++)
            {
                QuestObjectiveDefinition objective = definition.Objectives[index];
                if (objective == null || objective.ObjectiveId != objectiveId) continue;
                if (state.objectiveProgress == null ||
                    state.objectiveProgress.Length != definition.Objectives.Length)
                    state.objectiveProgress = new int[definition.Objectives.Length];

                int previous = Mathf.Clamp(state.objectiveProgress[index], 0, objective.RequiredCount);
                long accumulatedProgress = (long)previous + amount;
                int updatedProgress = (int)Math.Min((long)objective.RequiredCount, accumulatedProgress);
                state.objectiveProgress[index] = updatedProgress;
                if (updatedProgress == previous) return false;

                TryCompleteQuest(definition, state);
                RefreshObjectiveLine();
                ProgressChanged?.Invoke();
                return true;
            }

            return false;
        }

        private void TryCompleteQuest(QuestDefinition definition, QuestProgressState state)
        {
            for (int index = 0; index < definition.Objectives.Length; index++)
            {
                QuestObjectiveDefinition objective = definition.Objectives[index];
                if (objective == null || state.objectiveProgress == null ||
                    index >= state.objectiveProgress.Length ||
                    state.objectiveProgress[index] < objective.RequiredCount)
                    return;
            }

            activeQuests.Remove(state);
            if (!completedQuestIds.Contains(definition.QuestId))
                completedQuestIds.Add(definition.QuestId);
            if (progression != null && definition.ExperienceReward > 0)
                progression.AddExperience(definition.ExperienceReward);
            if (inventory != null && definition.CurrencyReward > 0)
                inventory.AddCurrency(definition.CurrencyReward);
        }

        private QuestProgressState FindActiveState(string questId)
        {
            for (int index = 0; index < activeQuests.Count; index++)
            {
                if (activeQuests[index] != null && activeQuests[index].questId == questId)
                    return activeQuests[index];
            }
            return null;
        }

        private QuestDefinition FindDefinition(string questId)
        {
            if (string.IsNullOrEmpty(questId) || availableQuests == null) return null;
            for (int index = 0; index < availableQuests.Length; index++)
            {
                QuestDefinition definition = availableQuests[index];
                if (definition != null && definition.QuestId == questId) return definition;
            }
            return null;
        }

        private static int FindSavedProgress(QuestObjectiveProgressSaveData[] saved,
            string objectiveId, int maximum)
        {
            if (saved == null) return 0;
            for (int index = 0; index < saved.Length; index++)
            {
                if (saved[index] != null && saved[index].objectiveId == objectiveId)
                    return Mathf.Clamp(saved[index].progress, 0, maximum);
            }
            return 0;
        }

        private void RefreshObjectiveLine()
        {
            cachedObjectiveLine = string.Empty;
            for (int questIndex = 0; questIndex < activeQuests.Count; questIndex++)
            {
                QuestProgressState state = activeQuests[questIndex];
                QuestDefinition definition = FindDefinition(state.questId);
                if (definition == null || definition.Objectives == null) continue;

                for (int objectiveIndex = 0; objectiveIndex < definition.Objectives.Length; objectiveIndex++)
                {
                    QuestObjectiveDefinition objective = definition.Objectives[objectiveIndex];
                    if (objective == null) continue;
                    int progress = state.objectiveProgress != null &&
                                   objectiveIndex < state.objectiveProgress.Length
                        ? state.objectiveProgress[objectiveIndex] : 0;
                    if (progress >= objective.RequiredCount) continue;

                    cachedObjectiveLine = definition.DisplayTitle + " — " +
                        objective.DisplayDescription + " (" + progress + "/" +
                        objective.RequiredCount + ")";
                    return;
                }
            }
        }
    }
}