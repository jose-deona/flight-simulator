using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Crashes the plane when it hits something too hard: the flight model stops, the plane
    /// breaks into pieces and <see cref="Crashed"/> is raised, so the HUD, the camera or a game
    /// manager can react.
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

        [Header("Wreck")]
        [Tooltip("Fraction of the plane's velocity the pieces keep when it breaks apart.")]
        [SerializeField, Range(0f, 1f)] private float pieceSpeedKept = 0.5f;

        [Tooltip("Random extra speed (m/s) in any direction, so the pieces fly apart.")]
        [SerializeField, Min(0f)] private float pieceSpread = 10f;

        [Tooltip("Seconds before the pieces are removed. 0 keeps them.")]
        [SerializeField, Min(0f)] private float pieceLifetime = 15f;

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
            BreakApart();

            Crashed?.Invoke(this);
        }

        /// <summary>
        /// Every child with a collider (fuselage, wings, tail) comes loose as its own physics piece,
        /// keeping part of the plane's momentum plus a random spread. The plane object itself stays
        /// where it crashed and stops, so the cameras following it keep looking at the wreck.
        /// </summary>
        private void BreakApart()
        {
            float totalVolume = 0f;
            var pieces = new List<Transform>();
            foreach (Transform child in transform)
            {
                Collider pieceCollider = child.GetComponent<Collider>();
                if (pieceCollider != null)
                {
                    pieces.Add(child);
                    totalVolume += Volume(pieceCollider);
                }
            }

            foreach (Transform piece in pieces)
            {
                float share = totalVolume > 0f ? Volume(piece.GetComponent<Collider>()) / totalVolume : 1f / pieces.Count;
                piece.SetParent(null, worldPositionStays: true);

                var pieceBody = piece.gameObject.AddComponent<Rigidbody>();
                pieceBody.mass = Mathf.Max(1f, body.mass * share);
                pieceBody.linearVelocity = CrashVelocity * pieceSpeedKept + UnityEngine.Random.insideUnitSphere * pieceSpread;
                pieceBody.angularVelocity = UnityEngine.Random.insideUnitSphere * 4f;

                if (pieceLifetime > 0f)
                {
                    Destroy(piece.gameObject, pieceLifetime);
                }
            }

            // With its pieces gone the plane object has no colliders left: hold it at the crash point.
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        private static float Volume(Collider pieceCollider)
        {
            Vector3 size = pieceCollider.bounds.size;
            return size.x * size.y * size.z;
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
