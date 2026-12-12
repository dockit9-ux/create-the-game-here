using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EchoesOfTheRift.Pooling
{
    /// <summary>
    /// Persistent, prefab-keyed pool for short-lived effects and projectiles.
    /// Untracked objects are destroyed on release, so procedural fallbacks remain safe.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RuntimeObjectPool : MonoBehaviour
    {
        private const int MaximumRetainedPerPrefab = 16;
        private static RuntimeObjectPool instance;

        private readonly Dictionary<GameObject, Queue<GameObject>> available =
            new Dictionary<GameObject, Queue<GameObject>>();
        private readonly Dictionary<GameObject, GameObject> prefabByInstance =
            new Dictionary<GameObject, GameObject>();
        private readonly HashSet<GameObject> storedInstances = new HashSet<GameObject>();
        private readonly Dictionary<GameObject, int> leaseIds = new Dictionary<GameObject, int>();
        private readonly Dictionary<PrimitiveType, GameObject> primitiveTemplates = new Dictionary<PrimitiveType, GameObject>();

        private Transform storageRoot;
        private int nextLeaseId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            GetOrCreate();
        }

        public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return null;
            return GetOrCreate().Rent(prefab, position, rotation);
        }

        public static GameObject SpawnPrimitive(
            PrimitiveType primitiveType, Vector3 position, Quaternion rotation, Vector3 localScale)
        {
            RuntimeObjectPool pool = GetOrCreate();
            GameObject template = pool.GetPrimitiveTemplate(primitiveType);
            GameObject instanceToSpawn = pool.Rent(template, position, rotation);
            instanceToSpawn.transform.localScale = localScale;
            return instanceToSpawn;
        }

        public static void Release(GameObject instanceToReturn)
        {
            if (instanceToReturn == null) return;
            GetOrCreate().Return(instanceToReturn);
        }

        public static void ReleaseAfter(GameObject instanceToReturn, float delaySeconds)
        {
            if (instanceToReturn == null) return;
            RuntimeObjectPool pool = GetOrCreate();
            int lease = pool.GetLeaseId(instanceToReturn);
            pool.StartCoroutine(pool.ReleaseAfterRoutine(
                instanceToReturn, Mathf.Max(0f, delaySeconds), lease));
        }

        private static RuntimeObjectPool GetOrCreate()
        {
            if (instance != null) return instance;

            GameObject root = new GameObject("[EOTR Runtime Object Pool]");
            instance = root.AddComponent<RuntimeObjectPool>();
            DontDestroyOnLoad(root);
            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
            GameObject storage = new GameObject("Inactive Pooled Objects");
            storage.transform.SetParent(transform, false);
            storageRoot = storage.transform;
        }

        private GameObject GetPrimitiveTemplate(PrimitiveType primitiveType)
        {
            if (primitiveTemplates.TryGetValue(primitiveType, out GameObject template) && template != null)
                return template;

            template = GameObject.CreatePrimitive(primitiveType);
            template.name = "[EOTR Pool Template] " + primitiveType;
            template.transform.SetParent(storageRoot, false);
            template.SetActive(false);
            primitiveTemplates[primitiveType] = template;
            return template;
        }

        private GameObject Rent(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (!available.TryGetValue(prefab, out Queue<GameObject> queue))
            {
                queue = new Queue<GameObject>();
                available.Add(prefab, queue);
            }

            GameObject item = null;
            while (queue.Count > 0 && item == null)
            {
                item = queue.Dequeue();
                if (item != null) storedInstances.Remove(item);
            }

            if (item == null)
            {
                item = Instantiate(prefab, position, rotation);
                prefabByInstance[item] = prefab;
            }
            else
            {
                item.transform.SetParent(null, true);
                item.transform.SetPositionAndRotation(position, rotation);
                item.name = prefab.name;
            }

            unchecked
            {
                nextLeaseId++;
                if (nextLeaseId <= 0) nextLeaseId = 1;
            }
            leaseIds[item] = nextLeaseId;

            if (!item.activeSelf)
                item.SetActive(true);
            return item;
        }

        private void Return(GameObject item)
        {
            if (item == null || storedInstances.Contains(item)) return;

            if (!prefabByInstance.TryGetValue(item, out GameObject prefab) || prefab == null ||
                !available.TryGetValue(prefab, out Queue<GameObject> queue))
            {
                prefabByInstance.Remove(item);
                leaseIds.Remove(item);
                Destroy(item);
                return;
            }

            if (queue.Count >= MaximumRetainedPerPrefab)
            {
                prefabByInstance.Remove(item);
                leaseIds.Remove(item);
                Destroy(item);
                return;
            }

            ParticleSystem[] particleSystems = item.GetComponentsInChildren<ParticleSystem>(true);
            for (int index = 0; index < particleSystems.Length; index++)
            {
                if (particleSystems[index] != null)
                    particleSystems[index].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            AudioSource[] audioSources = item.GetComponentsInChildren<AudioSource>(true);
            for (int index = 0; index < audioSources.Length; index++)
            {
                if (audioSources[index] != null)
                    audioSources[index].Stop();
            }

            item.SetActive(false);
            item.transform.SetParent(storageRoot, false);
            storedInstances.Add(item);
            queue.Enqueue(item);
        }

        private int GetLeaseId(GameObject item)
        {
            return item != null && leaseIds.TryGetValue(item, out int lease) ? lease : -1;
        }

        private IEnumerator ReleaseAfterRoutine(GameObject item, float delaySeconds, int lease)
        {
            if (delaySeconds > 0f)
                yield return new WaitForSeconds(delaySeconds);
            else
                yield return null;

            if (item != null && item.activeInHierarchy && GetLeaseId(item) == lease)
                Return(item);
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}
