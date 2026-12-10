using System.Collections;
using UnityEngine;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.World
{
    [DisallowMultipleComponent]
    public sealed class AncientLeverInteractable : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private Transform bridge;
        [SerializeField] private Vector3 raisedOffset = new Vector3(0f, 1.45f, 0f);
        [SerializeField, Min(0.1f)] private float movementDuration = 1.6f;
        private bool activated;
        private bool moving;

        public void Configure(Transform bridgeTarget, Vector3 offset)
        {
            bridge = bridgeTarget;
            raisedOffset = offset;
        }

        public bool CanInteract(GameObject interactor)
        {
            return !activated && !moving && bridge != null && interactor != null;
        }

        public string GetPrompt(GameObject interactor)
        {
            return activated
                ? string.Empty
                : GameLocale.Text("اسحب الرافعة لرفع الجسر", "Pull the lever to raise the bridge");
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            StartCoroutine(RaiseBridge(interactor));
        }

        private IEnumerator RaiseBridge(GameObject interactor)
        {
            moving = true;
            Vector3 start = bridge.position;
            Vector3 finish = start + raisedOffset;
            float elapsed = 0f;
            while (elapsed < movementDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / movementDuration));
                bridge.position = Vector3.Lerp(start, finish, progress);
                yield return null;
            }

            bridge.position = finish;
            activated = true;
            moving = false;
            QuestSignalBus.Publish("world.mechanism_activated", 1);
            PlayerSaveController save = interactor.GetComponentInParent<PlayerSaveController>();
            if (save != null && !save.SaveNow(out string error))
                Debug.LogWarning("Ancient mechanism checkpoint failed: " + error, this);
        }
    }
}