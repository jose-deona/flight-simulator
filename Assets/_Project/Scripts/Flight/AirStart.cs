using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Starts the plane already flying: gives it forward speed and sets the throttle
    /// when the scene starts, so it does not have to take off first.
    /// Place the plane in the air, pointing where it should fly.
    /// <see cref="PlaneRespawn"/> uses it again to send a respawned plane off.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class AirStart : MonoBehaviour
    {
        [Tooltip("Forward speed when the scene starts, in m/s. Keep it above the stall speed in the plane's stats.")]
        [SerializeField, Min(0f)] private float startSpeed = 100f;

        [Tooltip("Throttle when the scene starts.")]
        [SerializeField, Range(0f, 1f)] private float startThrottle = 0.6f;

        /// <summary>Starts the plane stopped on the ground, with the engine idling, instead of flying.</summary>
        public void StartStopped()
        {
            startSpeed = 0f;
            startThrottle = 0f;
        }

        // Start runs after every Awake, so this wins over the throttle set by the input scripts.
        private void Start()
        {
            Launch();
        }

        /// <summary>Sets the plane flying straight ahead at the start speed and throttle, without any spin.</summary>
        public void Launch()
        {
            Rigidbody body = GetComponent<Rigidbody>();
            body.linearVelocity = transform.forward * startSpeed;
            body.angularVelocity = Vector3.zero;
            GetComponent<PlaneController>().Input.Throttle = startThrottle;
        }
    }
}
