using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class CampfireRestInteractable : MonoBehaviour, IWorldInteractable
    {
        [SerializeField, Min(0f)] private float healthRestore = 45f;
        [SerializeField, Min(0f)] private float energyRestore = 50f;
        [SerializeField, Min(0f)] private float staminaRestore = 50f;

        public bool CanInteract(GameObject interactor)
        {
            if (interactor == null) return false;
            CombatHealth health = interactor.GetComponentInParent<CombatHealth>();
            EnergyResource energy = interactor.GetComponentInParent<EnergyResource>();
            StaminaResource stamina = interactor.GetComponentInParent<StaminaResource>();
            bool needsHealth = health != null && health.CurrentHealth < health.MaximumHealth;
            bool needsEnergy = energy != null && energy.Current < energy.Maximum;
            bool needsStamina = stamina != null && stamina.Current < stamina.Maximum;
            return needsHealth || needsEnergy || needsStamina;
        }

        public string GetPrompt(GameObject interactor)
        {
            return CanInteract(interactor)
                ? GameLocale.Text("استرح عند النار واستعد عافيتك", "Rest at the campfire to recover")
                : GameLocale.Text("أنت بكامل عافيتك", "You are fully rested");
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            CombatHealth health = interactor.GetComponentInParent<CombatHealth>();
            EnergyResource energy = interactor.GetComponentInParent<EnergyResource>();
            StaminaResource stamina = interactor.GetComponentInParent<StaminaResource>();
            if (health != null) health.Restore(healthRestore);
            if (energy != null) energy.Restore(energyRestore);
            if (stamina != null) stamina.Restore(staminaRestore);
            QuestSignalBus.Publish("world.campfire_used", 1);

            PlayerSaveController save = interactor.GetComponentInParent<PlayerSaveController>();
            if (save != null && !save.SaveNow(out string error))
                Debug.LogWarning("Campfire checkpoint failed: " + error, this);
        }
    }
}