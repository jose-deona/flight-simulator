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
            // Lift, drag, rotation and stall are added in the next steps.
        }

        /// <summary>Engine force along the nose, proportional to the throttle.</summary>
        private void ApplyThrust()
        {
            float thrust = input.Throttle * stats.MaxThrust;
            body.AddForce(transform.forward * thrust, ForceMode.Force);
        }
    }
}
