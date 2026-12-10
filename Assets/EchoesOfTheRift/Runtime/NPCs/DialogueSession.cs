using UnityEngine;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Quests;

namespace EchoesOfTheRift.NPCs
{
    [DisallowMultipleComponent]
    public sealed class DialogueSession : MonoBehaviour
    {
        private NPCDefinition currentNpc;
        private QuestLog questLog;
        private int lineIndex;
        private bool offeringQuest;
        private string resultMessage;

        public bool IsActive => currentNpc != null;
        public bool IsOfferingQuest => offeringQuest;
        public string SpeakerName => currentNpc != null ? currentNpc.DisplayName : string.Empty;
        public string CurrentLine
        {
            get
            {
                if (currentNpc == null || currentNpc.DialogueLines == null ||
                    lineIndex < 0 || lineIndex >= currentNpc.DialogueLines.Length)
                    return string.Empty;
                LocalizedLine line = currentNpc.DialogueLines[lineIndex];
                return line != null ? line.Resolve() : string.Empty;
            }
        }
        public string ResultMessage => resultMessage;
        public string QuestChoicePrompt => GameLocale.Text("هل تقبل هذه المهمة؟", "Will you accept this quest?");

        public bool Begin(NPCDefinition npc, QuestLog activeQuestLog)
        {
            if (npc == null || IsActive || npc.DialogueLines == null || npc.DialogueLines.Length == 0)
                return false;
            currentNpc = npc;
            questLog = activeQuestLog;
            lineIndex = 0;
            offeringQuest = false;
            resultMessage = string.Empty;
            return true;
        }

        public void Advance()
        {
            if (currentNpc == null || offeringQuest) return;
            lineIndex++;
            if (currentNpc.DialogueLines != null && lineIndex < currentNpc.DialogueLines.Length)
                return;

            if (!string.IsNullOrWhiteSpace(currentNpc.QuestIdToOffer) &&
                questLog != null && !questLog.IsCompleted(currentNpc.QuestIdToOffer))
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
            currentNpc = null;
            questLog = null;
            lineIndex = 0;
            offeringQuest = false;
            resultMessage = string.Empty;
        }
    }
}