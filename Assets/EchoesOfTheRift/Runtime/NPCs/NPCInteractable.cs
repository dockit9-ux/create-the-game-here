using UnityEngine;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.NPCs
{
    [DisallowMultipleComponent]
    public sealed class NPCInteractable : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private NPCDefinition definition;
        [SerializeField] private string promptArabic = "تحدث";
        [SerializeField] private string promptEnglish = "Talk";

        public void Configure(NPCDefinition npcDefinition) { definition = npcDefinition; }

        public bool CanInteract(GameObject interactor)
        {
            if (definition == null || interactor == null) return false;
            DialogueSession session = interactor.GetComponentInParent<DialogueSession>();
            return session != null && !session.IsActive;
        }

        public string GetPrompt(GameObject interactor)
        {
            DialogueSession session = interactor != null
                ? interactor.GetComponentInParent<DialogueSession>() : null;
            if (session != null && session.IsActive) return string.Empty;
            return GameLocale.Text(promptArabic, promptEnglish) +
                (definition != null ? ": " + definition.DisplayName : string.Empty);
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            interactor.GetComponentInParent<DialogueSession>()?.Begin(
                definition, interactor.GetComponentInParent<QuestLog>());
        }
    }
}