using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.World
{
    /// <summary>Persistent flags for world objects addressed by stable, region-qualified IDs.</summary>
    [DisallowMultipleComponent]
    public sealed class WorldPersistentState : MonoBehaviour
    {
        [SerializeField] private List<string> openedCacheIds = new List<string>();
        [SerializeField] private List<string> openedDoorIds = new List<string>();
        [SerializeField] private List<string> activatedMechanismIds = new List<string>();
        [SerializeField] private List<string> destroyedObjectIds = new List<string>();
        [SerializeField] private List<string> collectedWorldDropIds = new List<string>();

        public bool IsCacheOpened(string id) => Contains(openedCacheIds, id);
        public bool IsDoorOpened(string id) => Contains(openedDoorIds, id);
        public bool IsMechanismActivated(string id) => Contains(activatedMechanismIds, id);
        public bool IsObjectDestroyed(string id) => Contains(destroyedObjectIds, id);
        public bool IsWorldDropCollected(string id) => Contains(collectedWorldDropIds, id);

        public bool MarkCacheOpened(string id) => AddUnique(openedCacheIds, id);
        public bool MarkDoorOpened(string id) => AddUnique(openedDoorIds, id);
        public bool MarkMechanismActivated(string id) => AddUnique(activatedMechanismIds, id);
        public bool MarkObjectDestroyed(string id) => AddUnique(destroyedObjectIds, id);
        public bool MarkWorldDropCollected(string id) => AddUnique(collectedWorldDropIds, id);

        public void Capture(GameSaveData data)
        {
            if (data == null) return;
            data.openedCacheIds = openedCacheIds.ToArray();
            data.openedDoorIds = openedDoorIds.ToArray();
            data.activatedMechanismIds = activatedMechanismIds.ToArray();
            data.destroyedObjectIds = destroyedObjectIds.ToArray();
            data.collectedWorldDropIds = collectedWorldDropIds.ToArray();
        }

        public void Restore(GameSaveData data)
        {
            RestoreList(openedCacheIds, data != null ? data.openedCacheIds : null);
            RestoreList(openedDoorIds, data != null ? data.openedDoorIds : null);
            RestoreList(activatedMechanismIds, data != null ? data.activatedMechanismIds : null);
            RestoreList(destroyedObjectIds, data != null ? data.destroyedObjectIds : null);
            RestoreList(collectedWorldDropIds, data != null ? data.collectedWorldDropIds : null);
        }

        private static bool Contains(List<string> values, string id)
        {
            return !string.IsNullOrWhiteSpace(id) && values != null && values.Contains(id);
        }

        private static bool AddUnique(List<string> values, string id)
        {
            if (string.IsNullOrWhiteSpace(id) || values == null || values.Contains(id))
                return false;
            values.Add(id);
            return true;
        }

        private static void RestoreList(List<string> destination, string[] source)
        {
            destination.Clear();
            if (source == null) return;
            for (int index = 0; index < source.Length; index++)
            {
                string id = source[index];
                if (!string.IsNullOrWhiteSpace(id) && !destination.Contains(id))
                    destination.Add(id);
            }
        }
    }
}
