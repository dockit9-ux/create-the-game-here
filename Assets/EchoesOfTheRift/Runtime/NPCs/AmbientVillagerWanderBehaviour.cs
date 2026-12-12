using System;
using UnityEngine;

namespace EchoesOfTheRift.NPCs
{
    /// <summary>
    /// Small local-space-independent route walker for non-quest village residents.
    /// Routes are authored in world space and movement pauses automatically with game time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AmbientVillagerWanderBehaviour : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float moveSpeed = 0.75f;
        [SerializeField, Min(1f)] private float turnSpeed = 300f;
        [SerializeField, Min(0f)] private float pauseAtWaypointSeconds = 1.1f;
        [SerializeField, Min(0.05f)] private float arrivalDistance = 0.22f;

        private Vector3[] waypoints = Array.Empty<Vector3>();
        private int waypointIndex;
        private float pauseUntil;
        private bool configured;

        public bool HasRoute => waypoints != null && waypoints.Length >= 2;

        public void Configure(Vector3[] route, float speed = 0.75f,
            float rotationSpeed = 300f, float pauseSeconds = 1.1f)
        {
            if (route == null || route.Length < 2)
            {
                waypoints = Array.Empty<Vector3>();
                configured = false;
                waypointIndex = 0;
                return;
            }

            waypoints = new Vector3[route.Length];
            for (int index = 0; index < route.Length; index++)
                waypoints[index] = route[index];

            moveSpeed = Mathf.Max(0.05f, speed);
            turnSpeed = Mathf.Max(1f, rotationSpeed);
            pauseAtWaypointSeconds = Mathf.Max(0f, pauseSeconds);
            waypointIndex = 0;
            configured = true;
        }

        private void Start()
        {
            pauseUntil = Time.time + pauseAtWaypointSeconds;
        }

        private void Update()
        {
            if (!configured || !HasRoute || Time.time < pauseUntil || Time.deltaTime <= 0f)
                return;

            Vector3 current = transform.position;
            Vector3 destination = waypoints[waypointIndex];
            Vector3 direction = destination - current;
            direction.y = 0f;

            if (direction.sqrMagnitude <= arrivalDistance * arrivalDistance)
            {
                waypointIndex = (waypointIndex + 1) % waypoints.Length;
                pauseUntil = Time.time + pauseAtWaypointSeconds;
                return;
            }

            Vector3 facing = direction.normalized;
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                Quaternion.LookRotation(facing, Vector3.up),
                turnSpeed * Time.deltaTime);

            Vector3 next = Vector3.MoveTowards(
                current, destination, moveSpeed * Time.deltaTime);
            next.y = current.y;
            transform.position = next;
        }
    }
}
