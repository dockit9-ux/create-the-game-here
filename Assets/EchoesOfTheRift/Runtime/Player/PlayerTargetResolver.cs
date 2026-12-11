using UnityEngine;

namespace EchoesOfTheRift.Player
{
    /// <summary>
    /// Shared, rate-limited lookup for the single active Player-tagged transform.
    /// Enemy and boss brains use the same cache so crowds do not scan the scene independently.
    /// </summary>
    public static class PlayerTargetResolver
    {
        public const float LookupRetrySeconds = 0.75f;

        private static Transform cachedPlayer;
        private static float nextLookupTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCacheForRuntimeSession()
        {
            cachedPlayer = null;
            nextLookupTime = 0f;
        }

        public static Transform Resolve()
        {
            if (cachedPlayer != null && cachedPlayer.gameObject.activeInHierarchy)
                return cachedPlayer;

            if (Time.time < nextLookupTime)
                return null;

            nextLookupTime = Time.time + LookupRetrySeconds;
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            cachedPlayer = player != null && player.activeInHierarchy
                ? player.transform
                : null;
            return cachedPlayer;
        }
    }
}
