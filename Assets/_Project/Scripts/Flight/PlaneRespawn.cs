using System;
using FlightSimulator.Combat;
using Unity.Cinemachine;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Brings a crashed plane back where and how it started: the same object is put back together
    /// instead of spawning a new one, so the camera, the HUD and the enemies that follow it keep
    /// working. Every <see cref="IRespawnable"/> part of the plane resets itself, <see cref="AirStart"/>
    /// sends it off again, and for a few seconds it cannot be hurt, so it is not shot down on arrival.
    ///
    /// It only knows how to respawn, not when: <c>PlayerLives</c> decides that.
    /// </summary>
    [RequireComponent(typeof(PlaneCrash), typeof(AirStart), typeof(Rigidbody))]
    public class PlaneRespawn : MonoBehaviour
    {
        [Tooltip("Seconds after respawning during which the plane takes no damage.")]
        [SerializeField, Min(0f)] private float invulnerableTime = 3f;

        private Rigidbody body;
        private AirStart airStart;
        private Health health;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private float invulnerableUntil;

        /// <summary>Raised right after the plane has respawned.</summary>
        public event Action<PlaneRespawn> Respawned;

        /// <summary>True for a few seconds after respawning, while the plane takes no damage.</summary>
        public bool IsInvulnerable => Time.time < invulnerableUntil;

        // Where the plane is placed in the scene is where it comes back.
        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            airStart = GetComponent<AirStart>();
            health = GetComponent<Health>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        private void Update()
        {
            if (health != null && health.IsInvulnerable && !IsInvulnerable)
            {
                health.IsInvulnerable = false;
            }
        }

        /// <summary>Puts the plane back together at its starting point and sends it flying again.</summary>
        public void Respawn()
        {
            Vector3 jump = spawnPosition - transform.position;

            foreach (IRespawnable part in GetComponents<IRespawnable>())
            {
                part.OnRespawn();
            }

            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            body.position = spawnPosition;
            body.rotation = spawnRotation;
            airStart.Launch();

            // The cameras following the plane jump with it instead of sweeping across the map.
            CinemachineCore.OnTargetObjectWarped(transform, jump);

            invulnerableUntil = Time.time + invulnerableTime;
            if (health != null && invulnerableTime > 0f)
            {
                health.IsInvulnerable = true;
            }

            Respawned?.Invoke(this);
        }
    }
}
