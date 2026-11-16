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
        [SerializeField] private PlaneStats stats;
        [SerializeField] private PlaneInput input = new PlaneInput();

        private Rigidbody body;

        /// <summary>Commands for this frame. Written by the pilot (player or AI).</summary>
        public PlaneInput Input => input;

        public PlaneStats Stats => stats;

        /// <summary>Speed along the plane's nose direction, in m/s. Negative if flying backwards.</summary>
        public float ForwardSpeed => Vector3.Dot(body.linearVelocity, transform.forward);

        /// <summary>Height above the world origin, in metres.</summary>
        public float Altitude => transform.position.y;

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
            // Stall is added in the next step.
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
            body.AddForce(transform.up * lift, ForceMode.Force);
        }

        /// <summary>
        /// 1 when flying exactly where the nose points, up to 2 with the nose
        /// raised 10 degrees above the direction of travel, 0 when 10 degrees below.
        /// </summary>
        private float AngleOfAttackFactor()
        {
            Vector3 localVelocity = transform.InverseTransformDirection(body.linearVelocity);
            float angleOfAttack = Mathf.Atan2(-localVelocity.y, localVelocity.z) * Mathf.Rad2Deg;
            return Mathf.Clamp(1f + angleOfAttack / 10f, 0f, 2f);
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
        /// Turns the plane at the rates in the stats, scaled by the stick.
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
                -input.Roll * stats.RollRate);

            body.angularVelocity = transform.TransformDirection(localRates * Mathf.Deg2Rad);
        }
    }
}
