using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Flight model of a plane. Reads the pilot's commands from <see cref="Input"/>
    /// and the plane's tuning from a <see cref="PlaneStats"/> asset, and turns them
    /// into forces and rotations on the Rigidbody.
    /// It does not know who the pilot is: the player and the AI fill the same input,
    /// nor how the plane flies: the stats pick an <see cref="IFlightModel"/> that does (Strategy pattern),
    /// and <see cref="FlyWith"/> swaps it for another one.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PlaneController : MonoBehaviour, IRespawnable
    {
        [SerializeField] private PlaneStats stats;
        [SerializeField] private PlaneInput input = new PlaneInput();

        private Rigidbody body;
        private IFlightModel flight;

        /// <summary>
        /// Colliders the plane is touching right now (runway, ground, buildings...), once for each part of the plane that
        /// touches them: with one wheel in the air the other two are still on the ground.
        /// </summary>
        private readonly List<Collider> contacts = new List<Collider>();

        /// <summary>Commands for this frame. Written by the pilot (player or AI).</summary>
        public PlaneInput Input => input;

        public PlaneStats Stats => stats;

        /// <summary>Speed along the plane's nose direction, in m/s. Negative if flying backwards.</summary>
        public float ForwardSpeed => Vector3.Dot(body.linearVelocity, transform.forward);

        /// <summary>Height above the world origin, in metres.</summary>
        public float Altitude => transform.position.y;

        /// <summary>
        /// Compass heading of the nose, in degrees from 0 to 360: 0 is north (world +Z), 90 east (+X).
        /// </summary>
        public float Heading
        {
            get
            {
                Vector3 nose = transform.forward;
                float heading = Mathf.Atan2(nose.x, nose.z) * Mathf.Rad2Deg;
                return heading < 0f ? heading + 360f : heading;
            }
        }

        /// <summary>Angle of the nose above the horizon, in degrees: from -90 (straight down) to 90 (straight up).</summary>
        public float Pitch => Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;

        /// <summary>
        /// Bank angle, in degrees from -180 to 180: positive with the right wing down, 180 upside down.
        /// </summary>
        public float Roll => Mathf.Atan2(-transform.right.y, transform.up.y) * Mathf.Rad2Deg;

        /// <summary>
        /// Angle between the nose and the direction of travel in the plane's vertical plane, in degrees:
        /// positive with the nose above where the plane is going. Lift grows with it.
        /// </summary>
        public float AngleOfAttack
        {
            get
            {
                Vector3 localVelocity = transform.InverseTransformDirection(body.linearVelocity);
                return Mathf.Atan2(-localVelocity.y, localVelocity.z) * Mathf.Rad2Deg;
            }
        }

        /// <summary>
        /// True while the plane is touching something, such as sitting on the runway.
        /// Counted with collision enter/exit rather than per-frame contacts, so it stays
        /// right while the Rigidbody sleeps on the ground.
        /// </summary>
        public bool IsGrounded
        {
            get
            {
                if (HasWheelsOnGround)
                {
                    return true;
                }

                // A collider destroyed or switched off while touching never sends an exit.
                contacts.RemoveAll(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
                return contacts.Count > 0;
            }
        }

        /// <summary>Slowest speed, in m/s, at which the wings hold the plane up in level flight.</summary>
        public float StallSpeed => flight != null ? flight.StallSpeed : 0f;

        /// <summary>
        /// True while the wings are not holding the plane up, for example when flying slower than the stall speed.
        /// Never true on the ground, where being slow is normal (before take-off or after landing).
        /// </summary>
        public bool IsStalled => flight != null && flight.IsStalled;

        /// <summary>
        /// Set by the landing gear while its wheels are on the ground, or a hand above it: a small bounce does not count
        /// as flying, or the flight computer would move the nose of a plane that is almost stopped. Meanwhile the gear
        /// turns the plane, and not the flight model.
        /// </summary>
        public bool HasWheelsOnGround { get; set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();

            if (stats == null)
            {
                Debug.LogError($"{name}: PlaneController has no PlaneStats assigned.", this);
                enabled = false;
                return;
            }

            body.mass = stats.Mass;
            body.useGravity = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            flight = stats.Model == FlightModelKind.Aerodynamic
                ? new AerodynamicFlightModel(this, body, stats)
                : new ArcadeFlightModel(this, body, stats);
        }

        /// <summary>
        /// Flies the plane with another model instead of the one its stats pick, for example one that
        /// follows a plane flown somewhere else. The effects and sounds that read the plane do not notice.
        /// </summary>
        public void FlyWith(IFlightModel model)
        {
            flight = model;
        }

        private void FixedUpdate()
        {
            flight.Fly(Time.fixedDeltaTime);
        }

        public void OnRespawn()
        {
            // The parts that broke off in the crash never said that they stopped touching.
            contacts.Clear();
            flight.Reset();
        }

        private void OnCollisionEnter(Collision collision)
        {
            contacts.Add(collision.collider);
        }

        private void OnCollisionExit(Collision collision)
        {
            contacts.Remove(collision.collider);
        }
    }
}
