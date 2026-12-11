using UnityEngine;
using EchoesOfTheRift.Combat;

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
            {
                CombatHealth cachedHealth = cachedPlayer.GetComponentInParent<CombatHealth>();
                if (cachedHealth != null && cachedHealth.IsAlive)
                    return cachedPlayer;

                cachedPlayer = null;
            }

            if (Time.time < nextLookupTime)
                return null;

            nextLookupTime = Time.time + LookupRetrySeconds;
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            CombatHealth playerHealth = player != null
                ? player.GetComponentInParent<CombatHealth>()
                : null;
            cachedPlayer = player != null && player.activeInHierarchy &&
                playerHealth != null && playerHealth.IsAlive
                    ? player.transform
                    : null;
            return cachedPlayer;
        }

        /// <summary>
        /// Invalidates only the exact cached player that became stale. Other callers cannot
        /// clear a newer respawned player, and all AI callers share the same retry window.
        /// </summary>
        public static void Invalidate(Transform stalePlayer)
        {
            if (stalePlayer == null || cachedPlayer != stalePlayer)
                return;

            cachedPlayer = null;
            nextLookupTime = Time.time + LookupRetrySeconds;
        }
    }
}
