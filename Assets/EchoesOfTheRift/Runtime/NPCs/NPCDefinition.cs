using UnityEngine;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.NPCs
{
    [CreateAssetMenu(menuName = "Echoes of the Rift/NPC/Dialogue", fileName = "NPC_")]
    public sealed class NPCDefinition : ScriptableObject
    {
        [SerializeField] private string npcId = "npc.new";
        [SerializeField] private LocalizedLine displayName = new LocalizedLine();
        [SerializeField] private LocalizedLine[] dialogueLines;
        [SerializeField] private string questIdToOffer;

        public string NpcId => npcId;
        public string DisplayName => displayName != null ? displayName.Resolve() : npcId;
        public LocalizedLine[] DialogueLines => dialogueLines;
        public string QuestIdToOffer => questIdToOffer;

        public void Configure(string id, LocalizedLine name, LocalizedLine[] lines, string questId)
        {
            npcId = id;
            displayName = name;
            dialogueLines = lines ?? System.Array.Empty<LocalizedLine>();
            questIdToOffer = questId;
        }
    }
}