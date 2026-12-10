using System;
using UnityEngine;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.Quests
{
    [Serializable]
    public sealed class QuestObjectiveDefinition
    {
        [SerializeField] private string objectiveId;
        [SerializeField] private string signalId;
        [SerializeField, TextArea] private string descriptionArabic;
        [SerializeField, TextArea] private string descriptionEnglish;
        [SerializeField, Min(1)] private int requiredCount = 1;

        public string ObjectiveId => objectiveId;
        public string SignalId => signalId;
        public string DescriptionArabic => descriptionArabic;
        public string DisplayDescription => GameLocale.Text(descriptionArabic, descriptionEnglish);
        public int RequiredCount => requiredCount;

        public void Configure(string id, string signal, string description, int count,
            string englishDescription = "")
        {
            objectiveId = id;
            signalId = signal;
            descriptionArabic = description;
            descriptionEnglish = englishDescription;
            requiredCount = Mathf.Max(1, count);
        }
    }

    [CreateAssetMenu(menuName = "Echoes of the Rift/Quests/Quest", fileName = "Quest_")]
    public sealed class QuestDefinition : ScriptableObject
    {
        [SerializeField] private string questId = "quest.new";
        [SerializeField] private string titleArabic = "مهمة جديدة";
        [SerializeField] private string titleEnglish = "New Quest";
        [SerializeField, TextArea] private string descriptionArabic;
        [SerializeField, TextArea] private string descriptionEnglish;
        [SerializeField] private QuestObjectiveDefinition[] objectives;
        [SerializeField, Min(0)] private int experienceReward = 50;
        [SerializeField, Min(0)] private int currencyReward;

        public string QuestId => questId;
        public string TitleArabic => titleArabic;
        public string DescriptionArabic => descriptionArabic;
        public string DisplayTitle => GameLocale.Text(titleArabic, titleEnglish);
        public string DisplayDescription => GameLocale.Text(descriptionArabic, descriptionEnglish);
        public QuestObjectiveDefinition[] Objectives => objectives ?? Array.Empty<QuestObjectiveDefinition>();
        public int ExperienceReward => experienceReward;
        public int CurrencyReward => currencyReward;

        public void Configure(string id, string title, string description,
            QuestObjectiveDefinition[] questObjectives, int reward, int coins = 0,
            string englishTitle = "", string englishDescription = "")
        {
            questId = id;
            titleArabic = title;
            titleEnglish = string.IsNullOrWhiteSpace(englishTitle) ? title : englishTitle;
            descriptionArabic = description;
            descriptionEnglish = englishDescription;
            objectives = questObjectives ?? Array.Empty<QuestObjectiveDefinition>();
            experienceReward = Mathf.Max(0, reward);
            currencyReward = Mathf.Max(0, coins);
        }
    }
}