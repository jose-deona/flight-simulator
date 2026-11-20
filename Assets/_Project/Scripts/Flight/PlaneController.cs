using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Flight model of a plane. Reads the pilot's commands from <see cref="Input"/>
    /// and the plane's tuning from a <see cref="PlaneStats"/> asset, and turns them
    /// into forces and rotations on the Rigidbody.
    /// It does not know who the pilot is: the player and the AI fill the same input.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PlaneController : MonoBehaviour
    {
        /// <summary>Fraction of the normal lift the wings still produce while stalled.</summary>
        private const float StalledLiftFraction = 0.3f;

        /// <summary>How fast the nose falls towards the direction of travel when stalled, in degrees per second.</summary>
        private const float StallNoseDropRate = 90f;

        [SerializeField] private PlaneStats stats;
        [SerializeField] private PlaneInput input = new PlaneInput();

        private Rigidbody body;

        /// <summary>Colliders the plane is touching right now (runway, ground, buildings...).</summary>
        private readonly HashSet<Collider> contacts = new HashSet<Collider>();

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
                // A collider destroyed or switched off while touching never sends an exit.
                contacts.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
                return contacts.Count > 0;
            }
        }

        /// <summary>
        /// True when flying slower than the stall speed: the wings no longer hold the plane up.
        /// Never true on the ground, where being slow is normal (before take-off or after landing).
        /// </summary>
        public bool IsStalled => !IsGrounded && ForwardSpeed < stats.StallSpeed;

        /// <summary>
        /// How much the control surfaces bite, from 0 (stopped) to 1 (at or above the stall speed).
        /// </summary>
        private float ControlAuthority => Mathf.Clamp01(ForwardSpeed / stats.StallSpeed);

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
        }

        private void FixedUpdate()
        {
            ApplyThrust();
            ApplyLift();
            ApplyDrag();
            ApplyRotation();
            AlignVelocityWithNose();
        }

        private void OnCollisionEnter(Collision collision)
        {
            contacts.Add(collision.collider);
        }

        private void OnCollisionExit(Collision collision)
        {
            contacts.Remove(collision.collider);
        }

        /// <summary>Engine force along the nose, proportional to the throttle.</summary>
        private void ApplyThrust()
        {
            float thrust = input.Throttle * stats.MaxThrust;
            body.AddForce(transform.forward * thrust, ForceMode.Force);
        }

        /// <summary>
        /// Upward force from the wings, along the plane's up axis.
        /// Grows with forward speed squared and with the angle of attack
        /// (nose above the direction of travel gives more lift, below gives less).
        /// </summary>
        private void ApplyLift()
        {
            float speed = ForwardSpeed;
            if (speed <= 0f)
            {
                return;
            }

            float lift = stats.LiftCoefficient * speed * speed * AngleOfAttackFactor();
            if (IsStalled)
            {
                lift *= StalledLiftFraction;
            }

            body.AddForce(transform.up * lift, ForceMode.Force);
        }

        /// <summary>
        /// 1 when flying exactly where the nose points, up to 2 with the nose
        /// raised 10 degrees above the direction of travel, 0 when 10 degrees below.
        /// </summary>
        private float AngleOfAttackFactor()
        {
            return Mathf.Clamp(1f + AngleOfAttack / 10f, 0f, 2f);
        }

        /// <summary>Air resistance against the direction of travel, grows with speed squared.</summary>
        private void ApplyDrag()
        {
            Vector3 velocity = body.linearVelocity;
            float speedSquared = velocity.sqrMagnitude;
            if (speedSquared < 0.0001f)
            {
                return;
            }

            float drag = stats.DragCoefficient * speedSquared;
            body.AddForce(-velocity.normalized * drag, ForceMode.Force);
        }

        /// <summary>
        /// Turns the plane at the rates in the stats, scaled by the stick and by the
        /// control authority (controls go soft below the stall speed).
        /// Arcade style: the angular velocity is set directly, so the plane
        /// stops rotating as soon as the stick is released.
        /// </summary>
        private void ApplyRotation()
        {
            // Unity axes in the plane's local space:
            // X = pitch (positive is nose down), Y = yaw (positive is nose right),
            // Z = roll (positive is left wing down).
            Vector3 localRates = new Vector3(
                -input.Pitch * stats.PitchRate,
                input.Yaw * stats.YawRate,
                -input.Roll * stats.RollRate) * ControlAuthority;

            Vector3 localAngularVelocity = localRates * Mathf.Deg2Rad;
            localAngularVelocity.y += TailFinYawRate();

            Vector3 angularVelocity = transform.TransformDirection(localAngularVelocity);
            if (IsStalled)
            {
                angularVelocity += StallNoseDrop();
            }

            body.angularVelocity = angularVelocity;
        }

        /// <summary>
        /// Turns the direction of travel towards where the nose points, keeping the speed.
        /// The controls turn the nose much faster than lift alone can bend the flight path,
        /// so without this the nose spins while the plane keeps going the same way.
        /// The gap closes exponentially at <see cref="PlaneStats.VelocityAlignment"/> per second.
        /// It only works while the wings are flying: not on the ground, where pulling up
        /// would lift the plane off below the stall speed, and not while stalled, so a
        /// stalled plane still falls.
        /// </summary>
        private void AlignVelocityWithNose()
        {
            if (IsGrounded || IsStalled)
            {
                return;
            }

            Vector3 velocity = body.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 1f)
            {
                return;
            }

            float gap = Vector3.Angle(velocity, transform.forward) * Mathf.Deg2Rad;
            float turn = gap * (1f - Mathf.Exp(-stats.VelocityAlignment * ControlAuthority * Time.fixedDeltaTime));
            body.linearVelocity = Vector3.RotateTowards(velocity, transform.forward * speed, turn, 0f);
        }

        /// <summary>
        /// Tail fin effect, in radians per second around the plane's up axis.
        /// When the plane slips sideways (for example because banking tilted the lift
        /// to one side), the fin swings the nose towards the direction of travel.
        /// Without it a banked plane keeps pointing the same way and barely turns.
        /// Like the other controls, it fades out below the stall speed.
        /// </summary>
        private float TailFinYawRate()
        {
            Vector3 localVelocity = transform.InverseTransformDirection(body.linearVelocity);
            if (localVelocity.z <= 1f)
            {
                return 0f;
            }

            // Angle between the nose and the direction of travel seen from above; positive when slipping right.
            float sideslip = Mathf.Atan2(localVelocity.x, localVelocity.z);
            return sideslip * stats.YawStability * ControlAuthority;
        }

        /// <summary>
        /// While stalled the nose falls towards the direction the plane is actually moving
        /// (downwards when it loses height), stronger the slower it goes.
        /// </summary>
        private Vector3 StallNoseDrop()
        {
            Vector3 velocity = body.linearVelocity;
            if (velocity.sqrMagnitude < 1f)
            {
                return Vector3.zero;
            }

            // Axis that turns the nose towards the velocity; its length grows with the angle between them.
            Vector3 axis = Vector3.Cross(transform.forward, velocity.normalized);
            return axis * (1f - ControlAuthority) * StallNoseDropRate * Mathf.Deg2Rad;
        }
    }
}
