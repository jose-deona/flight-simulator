using System;
using System.Collections.Generic;
using FlightSimulator.Combat;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Turns hard impacts into damage and destroys the plane: the flight model stops, the plane
    /// breaks into pieces and <see cref="Crashed"/> is raised, so the HUD, the camera or a game
    /// manager can react.
    ///
    /// Impacts are measured as the speed into the surface (along the contact normal), not the
    /// total speed: touching down on a runway or skimming the ground at 70 m/s does nothing,
    /// flying into a wall or nose-first into the ground does. The damage goes through the
    /// plane's <see cref="IDamageable"/>, the same way bullets and missiles will.
    /// </summary>
    [RequireComponent(typeof(PlaneController), typeof(Rigidbody))]
    public class PlaneCrash : MonoBehaviour, IRespawnable
    {
        [Header("Impacts")]
        [Tooltip("Speed into the surface (m/s) below which an impact does no damage. A normal landing touches down at 2-4 m/s.")]
        [SerializeField, Min(0f)] private float minDamageImpactSpeed = 5f;

        [Tooltip("Damage per m/s of speed into the surface. With 100 health and 8, about 12.5 m/s destroys the plane.")]
        [SerializeField, Min(0f)] private float damagePerImpactSpeed = 8f;

        [Header("Wreck")]
        [Tooltip("Fraction of the plane's velocity the pieces keep when it breaks apart.")]
        [SerializeField, Range(0f, 1f)] private float pieceSpeedKept = 0.5f;

        [Tooltip("Random extra speed (m/s) in any direction, so the pieces fly apart.")]
        [SerializeField, Min(0f)] private float pieceSpread = 10f;

        [Tooltip("Seconds before the pieces are removed. 0 keeps them.")]
        [SerializeField, Min(0f)] private float pieceLifetime = 15f;

        private PlaneController plane;
        private Rigidbody body;
        private IDamageable damageable;
        private Health health;

        /// <summary>Airframe parts hidden by the crash; a respawn shows them again.</summary>
        private readonly List<GameObject> hiddenPieces = new List<GameObject>();

        /// <summary>Velocity before the last physics step: by OnCollisionEnter the impact has already slowed the body.</summary>
        private Vector3 velocityBeforeImpact;

        /// <summary>Raised once, when the plane crashes.</summary>
        public event Action<PlaneCrash> Crashed;

        public bool HasCrashed { get; private set; }

        /// <summary>
        /// True for a plane flown on another computer: its wreck falls differently on each one, so only the
        /// one of the pilot's computer can bring buildings down.
        /// </summary>
        public bool IsWreckHarmless { get; set; }

        /// <summary>Velocity the plane had when it crashed, in m/s.</summary>
        public Vector3 CrashVelocity { get; private set; }

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            body = GetComponent<Rigidbody>();
            damageable = GetComponent<IDamageable>();
            health = GetComponent<Health>();
        }

        // Running out of health, from a crash or later from bullets and missiles, destroys the plane.
        private void OnEnable()
        {
            if (health != null)
            {
                health.Died += OnDied;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.Died -= OnDied;
            }
        }

        private void OnDied(Health deadHealth)
        {
            Crash();
        }

        private void FixedUpdate()
        {
            velocityBeforeImpact = body.linearVelocity;
        }

        /// <summary>
        /// Deals damage scaled by how hard the plane hit. Without an IDamageable on the plane,
        /// any impact over the minimum crashes it straight away.
        /// </summary>
        private void OnCollisionEnter(Collision collision)
        {
            if (HasCrashed)
            {
                return;
            }

            float impactSpeed = ImpactSpeed(collision, out Vector3 impactPoint);
            if (impactSpeed < minDamageImpactSpeed)
            {
                return;
            }

            if (damageable == null)
            {
                Crash();
                return;
            }

            damageable.TakeDamage(impactSpeed * damagePerImpactSpeed, impactPoint, collision.gameObject);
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
        /// Puts the plane back together after a crash: the airframe parts show again and the flight
        /// model runs again. Where the plane goes and how fast is up to <see cref="PlaneRespawn"/>.
        /// </summary>
        public void OnRespawn()
        {
            foreach (GameObject piece in hiddenPieces)
            {
                if (piece != null)
                {
                    piece.SetActive(true);
                }
            }

            hiddenPieces.Clear();
            body.isKinematic = false;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            velocityBeforeImpact = Vector3.zero;
            CrashVelocity = Vector3.zero;
            HasCrashed = false;
            plane.enabled = true;
        }

        /// <summary>
        /// Every child with a collider (fuselage, wings, tail) leaves a copy of itself as its own
        /// physics piece, keeping part of the plane's momentum plus a random spread, and is hidden,
        /// so a respawn can show the same parts again. The plane object itself stays where it
        /// crashed and stops, so the cameras following it keep looking at the wreck.
        /// </summary>
        private void BreakApart()
        {
            float totalVolume = 0f;
            var pieces = new List<Transform>();
            foreach (Transform child in transform)
            {
                Collider pieceCollider = child.GetComponent<Collider>();
                if (pieceCollider != null && child.gameObject.activeSelf)
                {
                    pieces.Add(child);
                    totalVolume += Volume(pieceCollider);
                }
            }

            foreach (Transform piece in pieces)
            {
                float share = totalVolume > 0f ? Volume(piece.GetComponent<Collider>()) / totalVolume : 1f / pieces.Count;

                GameObject wreck = Instantiate(piece.gameObject, piece.position, piece.rotation);
                wreck.name = $"{name} {piece.name} (wreck)";
                wreck.transform.localScale = piece.lossyScale;
                piece.gameObject.SetActive(false);
                hiddenPieces.Add(piece.gameObject);
                if (IsWreckHarmless)
                {
                    wreck.AddComponent<HarmlessBody>();
                }

                var pieceBody = wreck.AddComponent<Rigidbody>();
                pieceBody.mass = Mathf.Max(1f, body.mass * share);
                pieceBody.linearVelocity = CrashVelocity * pieceSpeedKept + UnityEngine.Random.insideUnitSphere * pieceSpread;
                pieceBody.angularVelocity = UnityEngine.Random.insideUnitSphere * 4f;

                if (pieceLifetime > 0f)
                {
                    Destroy(wreck, pieceLifetime);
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

        /// <summary>Fastest speed into the surface among the contact points of a collision, in m/s, and where it was.</summary>
        private static float ImpactSpeed(Collision collision, out Vector3 point)
        {
            float fastest = 0f;
            point = collision.contactCount > 0 ? collision.GetContact(0).point : collision.transform.position;
            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
                if (speed > fastest)
                {
                    fastest = speed;
                    point = contact.point;
                }
            }

            return fastest;
        }
    }
}
