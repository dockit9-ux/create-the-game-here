using UnityEngine;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Player;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Settings;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.NPCs
{
    [DisallowMultipleComponent]
    public sealed class DialogueSession : MonoBehaviour
    {
        private NPCDefinition currentNpc;
        private QuestLog questLog;
        private int lineIndex;
        private bool offeringQuest;
        private bool usingCompletedQuestDialogue;
        private string resultMessage;

        private float previousTimeScale = 1f;
        private bool motorWasEnabled;
        private bool combatWasEnabled;
        private bool abilityWasEnabled;
        private bool interactorWasEnabled;
        private bool worldMapWasEnabled;
        private bool settingsWasEnabled;

        private ThirdPersonPlayerMotor motor;
        private PlayerCombatController combat;
        private PlayerAbilityCaster abilityCaster;
        private PlayerInteractor interactor;
        private MobileTouchInput mobileInput;
        private WorldMapController worldMap;
        private GameSettingsController settings;

        public bool IsActive => currentNpc != null;
        public bool IsOfferingQuest => offeringQuest;
        public string SpeakerName => currentNpc != null ? currentNpc.DisplayName : string.Empty;
        public string CurrentLine
        {
            get
            {
                LocalizedLine[] lines = ActiveDialogueLines;
                if (lines == null || lineIndex < 0 || lineIndex >= lines.Length)
                    return string.Empty;
                LocalizedLine line = lines[lineIndex];
                return line != null ? line.Resolve() : string.Empty;
            }
        }

        private LocalizedLine[] ActiveDialogueLines
        {
            get
            {
                if (usingCompletedQuestDialogue && currentNpc != null &&
                    currentNpc.CompletedQuestDialogueLines != null &&
                    currentNpc.CompletedQuestDialogueLines.Length > 0)
                    return currentNpc.CompletedQuestDialogueLines;
                return currentNpc != null ? currentNpc.DialogueLines : null;
            }
        }
        public string ResultMessage => resultMessage;
        public string QuestChoicePrompt => GameLocale.Text("هل تقبل هذه المهمة؟", "Will you accept this quest?");

        public bool Begin(NPCDefinition npc, QuestLog activeQuestLog)
        {
            if (npc == null || IsActive || npc.DialogueLines == null || npc.DialogueLines.Length == 0)
                return false;

            ResolvePlayerSystems();
            if ((settings != null && (settings.IsPaused || settings.IsSettingsOpen)) ||
                (worldMap != null && worldMap.IsOpen))
                return false;

            currentNpc = npc;
            questLog = activeQuestLog;
            usingCompletedQuestDialogue = activeQuestLog != null &&
                !string.IsNullOrWhiteSpace(npc.QuestIdToOffer) &&
                activeQuestLog.IsCompleted(npc.QuestIdToOffer) &&
                npc.CompletedQuestDialogueLines != null &&
                npc.CompletedQuestDialogueLines.Length > 0;
            lineIndex = 0;
            offeringQuest = false;
            resultMessage = string.Empty;
            EnterDialogueMode();
            return true;
        }

        private void ResolvePlayerSystems()
        {
            motor = GetComponent<ThirdPersonPlayerMotor>();
            combat = GetComponent<PlayerCombatController>();
            abilityCaster = GetComponent<PlayerAbilityCaster>();
            interactor = GetComponent<PlayerInteractor>();
            mobileInput = GetComponent<MobileTouchInput>();
            worldMap = GetComponent<WorldMapController>();
            settings = GetComponent<GameSettingsController>();
        }

        private void EnterDialogueMode()
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;

            motorWasEnabled = motor != null && motor.enabled;
            combatWasEnabled = combat != null && combat.enabled;
            abilityWasEnabled = abilityCaster != null && abilityCaster.enabled;
            interactorWasEnabled = interactor != null && interactor.enabled;
            worldMapWasEnabled = worldMap != null && worldMap.enabled;
            settingsWasEnabled = settings != null && settings.enabled;

            if (motor != null) motor.enabled = false;
            if (combat != null) combat.enabled = false;
            if (abilityCaster != null) abilityCaster.enabled = false;
            if (interactor != null) interactor.enabled = false;
            if (worldMap != null) worldMap.enabled = false;
            if (settings != null) settings.enabled = false;
            mobileInput?.SetInputBlocked(true);
        }

        private void ExitDialogueMode()
        {
            if (motor != null) motor.enabled = motorWasEnabled;
            if (combat != null) combat.enabled = combatWasEnabled;
            if (abilityCaster != null) abilityCaster.enabled = abilityWasEnabled;
            if (interactor != null) interactor.enabled = interactorWasEnabled;
            if (worldMap != null) worldMap.enabled = worldMapWasEnabled;
            if (settings != null) settings.enabled = settingsWasEnabled;
            mobileInput?.SetInputBlocked(false);
            Time.timeScale = previousTimeScale;
        }

        public void Advance()
        {
            if (currentNpc == null || offeringQuest) return;
            lineIndex++;
            LocalizedLine[] lines = ActiveDialogueLines;
            if (lines != null && lineIndex < lines.Length)
                return;

            if (!string.IsNullOrWhiteSpace(currentNpc.QuestIdToOffer) &&
                questLog != null && !questLog.IsCompleted(currentNpc.QuestIdToOffer) &&
                !questLog.IsActive(currentNpc.QuestIdToOffer))
            {
                offeringQuest = true;
                return;
            }
            Close();
        }

        public bool AcceptQuest()
        {
            if (!IsActive || !offeringQuest || currentNpc == null ||
                string.IsNullOrWhiteSpace(currentNpc.QuestIdToOffer))
                return false;

            bool accepted = questLog != null && questLog.Accept(currentNpc.QuestIdToOffer);
            resultMessage = accepted
                ? GameLocale.Text("قُبلت المهمة. راقب هدفك أعلى الشاشة.", "Quest accepted. Check your objective tracker.")
                : GameLocale.Text("هذه المهمة مقبولة أو مكتملة بالفعل.", "This quest is already active or completed.");
            offeringQuest = false;
            return accepted;
        }

        public void Close()
        {
            if (currentNpc == null) return;
            currentNpc = null;
            questLog = null;
            lineIndex = 0;
            offeringQuest = false;
            usingCompletedQuestDialogue = false;
            resultMessage = string.Empty;
            ExitDialogueMode();
        }

        private void OnDisable()
        {
            if (IsActive) Close();
        }
    }
}