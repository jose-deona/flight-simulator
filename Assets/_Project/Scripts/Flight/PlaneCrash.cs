using System;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Crashes the plane when it hits something too hard: the flight model stops and
    /// <see cref="Crashed"/> is raised, so the HUD, the camera or a game manager can react.
    ///
    /// "Too hard" is measured as the speed into the surface (along the contact normal),
    /// not the total speed: touching down on a runway or skimming the ground at 70 m/s
    /// is fine, flying into a wall or nose-first into the ground is not.
    /// </summary>
    [RequireComponent(typeof(PlaneController), typeof(Rigidbody))]
    public class PlaneCrash : MonoBehaviour
    {
        [Tooltip("Speed into the surface (m/s) that crashes the plane. A normal landing touches down at 2-4 m/s.")]
        [SerializeField, Min(0f)] private float crashImpactSpeed = 12f;

        private PlaneController plane;
        private Rigidbody body;

        /// <summary>Velocity before the last physics step: by OnCollisionEnter the impact has already slowed the body.</summary>
        private Vector3 velocityBeforeImpact;

        /// <summary>Raised once, when the plane crashes.</summary>
        public event Action<PlaneCrash> Crashed;

        public bool HasCrashed { get; private set; }

        /// <summary>Velocity the plane had when it crashed, in m/s.</summary>
        public Vector3 CrashVelocity { get; private set; }

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            body = GetComponent<Rigidbody>();
        }

        private void FixedUpdate()
        {
            velocityBeforeImpact = body.linearVelocity;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!HasCrashed && ImpactSpeed(collision) >= crashImpactSpeed)
            {
                Crash();
            }
        }

        /// <summary>
        /// Crashes the plane now, whatever hit it. Public so other systems (a missile, the
        /// edge of the map) can bring the plane down too. Does nothing if it already crashed.
        /// </summary>
        public void Crash()
        {
            if (HasCrashed)
            {
                return;
            }

            HasCrashed = true;
            CrashVelocity = velocityBeforeImpact;

            // The pilot no longer flies it: no thrust, lift or steering from here on.
            plane.enabled = false;

            Crashed?.Invoke(this);
        }

        /// <summary>Fastest speed into the surface among the contact points of a collision, in m/s.</summary>
        private static float ImpactSpeed(Collision collision)
        {
            float fastest = 0f;
            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                fastest = Mathf.Max(fastest, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal)));
            }

            return fastest;
        }
    }
}
