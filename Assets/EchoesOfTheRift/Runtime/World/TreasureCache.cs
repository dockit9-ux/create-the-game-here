using UnityEngine;
using UnityEngine.Events;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Quests;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class TreasureCache : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private string promptArabic = "افتح الصندوق";
        [SerializeField, Min(0f)] private float energyReward = 15f;
        [SerializeField, Min(0f)] private float healingReward = 10f;
        [SerializeField] private bool startsOpened;
        [SerializeField] private UnityEvent onOpened;

        private bool opened;
        public bool IsOpened => opened;

        private void Awake()
        {
            opened = startsOpened;
        }

        public bool CanInteract(GameObject interactor)
        {
            return !opened && interactor != null;
        }

        public string GetPrompt(GameObject interactor)
        {
            return opened ? string.Empty : promptArabic;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            opened = true;

            CombatHealth health = interactor.GetComponentInParent<CombatHealth>();
            EnergyResource resource = interactor.GetComponentInParent<EnergyResource>();
            if (health != null) health.Restore(healingReward);
            if (resource != null) resource.Restore(energyReward);
            QuestSignalBus.Publish("world.treasure_opened", 1);
            onOpened?.Invoke();
        }
    }
}
