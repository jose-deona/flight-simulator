using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.AI
{
    /// <summary>
    /// Scripted pilot that flies a plane around a <see cref="WaypointCircuit"/>.
    /// Like the player's input and the future ML-Agents pilot, it only fills the
    /// PlaneController's <see cref="PlaneInput"/>: the flight model does not know who flies it.
    ///
    /// It flies the way a person would with this flight model: it banks towards the next
    /// waypoint (a banked plane turns on its own), uses the elevator to hold the waypoint's
    /// height, and moves the throttle to keep a cruise speed.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class WaypointPilot : MonoBehaviour
    {
        [Tooltip("Route to fly. Several planes can share one circuit.")]
        [SerializeField] private WaypointCircuit circuit;

        [Tooltip("Distance (m) at which a waypoint counts as reached and the next one becomes the target.")]
        [SerializeField, Min(1f)] private float arrivalRadius = 120f;

        [Header("Turning")]
        [Tooltip("Steepest bank used to turn, in degrees.")]
        [SerializeField, Range(5f, 80f)] private float maxBankAngle = 50f;

        [Tooltip("Degrees of bank per degree of heading error, before the limit above.")]
        [SerializeField, Min(0f)] private float bankPerHeadingError = 1.5f;

        [Tooltip("How strongly the stick corrects the bank angle (stick per degree of error).")]
        [SerializeField, Min(0f)] private float rollGain = 0.05f;

        [Header("Height")]
        [Tooltip("Steepest climb or dive used to reach a waypoint's height, in degrees.")]
        [SerializeField, Range(1f, 45f)] private float maxClimbAngle = 15f;

        [Tooltip("Degrees of climb per metre of height error, before the limit above.")]
        [SerializeField, Min(0f)] private float climbPerMetre = 0.2f;

        [Tooltip("How strongly the stick corrects the nose angle (stick per degree of error).")]
        [SerializeField, Min(0f)] private float pitchGain = 0.08f;

        [Tooltip("Below this height (m) the pilot climbs at full rate, whatever the waypoint says.")]
        [SerializeField, Min(0f)] private float minimumAltitude = 60f;

        [Header("Avoiding obstacles")]
        [Tooltip("Seconds of flight ahead the pilot checks for buildings (distance = speed x time).")]
        [SerializeField, Min(0.5f)] private float lookAheadTime = 3f;

        [Tooltip("Angle (degrees) of the side and upward checks, measured from the nose.")]
        [SerializeField, Range(10f, 80f)] private float avoidCheckAngle = 35f;

        [Tooltip("Radius (m) of the checks, roughly the plane's half wingspan plus a margin.")]
        [SerializeField, Min(0.5f)] private float avoidCheckRadius = 10f;

        [Tooltip("Seconds the pilot keeps a chosen escape (left, right or up), so it does not flip between them.")]
        [SerializeField, Min(0f)] private float avoidCommitTime = 1.5f;

        [Header("Speed")]
        [Tooltip("Forward speed to hold, in m/s. Keep it well above the plane's stall speed.")]
        [SerializeField, Min(0f)] private float cruiseSpeed = 90f;

        [Tooltip("Throttle change per m/s of speed error.")]
        [SerializeField, Min(0f)] private float throttleGain = 0.05f;

        /// <summary>Way out chosen when something is ahead.</summary>
        private enum Escape { None, Left, Right, Up }

        private PlaneController plane;
        private int targetIndex;
        private Escape escape = Escape.None;
        private float escapeUntil;

        /// <summary>Waypoint the pilot is flying to.</summary>
        public Vector3 Target => circuit.GetPoint(targetIndex);

        /// <summary>
        /// Route to fly. For planes spawned from code (the training arena), set it before the
        /// pilot wakes up: spawn the plane under an inactive parent, set this, then activate it.
        /// </summary>
        public WaypointCircuit Circuit
        {
            get => circuit;
            set => circuit = value;
        }

        private void Awake()
        {
            plane = GetComponent<PlaneController>();

            if (circuit == null || circuit.Count == 0)
            {
                Debug.LogError($"{name}: WaypointPilot needs a WaypointCircuit with at least one waypoint.", this);
                enabled = false;
            }
        }

        private void Start()
        {
            targetIndex = circuit.Closest(transform.position);
        }

        private void Update()
        {
            // A crashed plane no longer flies (PlaneCrash turns the flight model off).
            if (!plane.enabled)
            {
                return;
            }

            if ((Target - transform.position).sqrMagnitude < arrivalRadius * arrivalRadius)
            {
                targetIndex = circuit.Next(targetIndex);
            }

            UpdateEscape();

            PlaneInput input = plane.Input;
            input.Roll = RollTowardsTarget();
            input.Pitch = PitchForHeight();
            input.Yaw = 0f;
            input.Throttle = Mathf.Clamp01(input.Throttle + (cruiseSpeed - plane.ForwardSpeed) * throttleGain * Time.deltaTime);
        }

        /// <summary>Banks into the turn: the further the target is to one side, the steeper the bank.</summary>
        private float RollTowardsTarget()
        {
            Vector3 toTarget = Target - transform.position;
            Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            Vector3 flatToTarget = Vector3.ProjectOnPlane(toTarget, Vector3.up);

            // Positive when the target is to the right.
            float headingError = Vector3.SignedAngle(flatForward, flatToTarget, Vector3.up);
            float wantedBank = Mathf.Clamp(headingError * bankPerHeadingError, -maxBankAngle, maxBankAngle);

            // Dodging an obstacle wins over the route: full bank towards the clear side,
            // or wings level while climbing over it.
            if (escape == Escape.Left)
            {
                wantedBank = -maxBankAngle;
            }
            else if (escape == Escape.Right)
            {
                wantedBank = maxBankAngle;
            }
            else if (escape == Escape.Up)
            {
                wantedBank = 0f;
            }

            return Mathf.Clamp((wantedBank - BankAngle()) * rollGain, -1f, 1f);
        }

        /// <summary>Raises or lowers the nose to fly towards the target's height.</summary>
        private float PitchForHeight()
        {
            float heightError = Target.y - transform.position.y;
            float wantedClimb = transform.position.y < minimumAltitude || escape == Escape.Up
                ? maxClimbAngle
                : Mathf.Clamp(heightError * climbPerMetre, -maxClimbAngle, maxClimbAngle);

            float noseAngle = Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            return Mathf.Clamp((wantedClimb - noseAngle) * pitchGain, -1f, 1f);
        }

        /// <summary>
        /// Looks ahead for buildings (or anything solid). If the way straight ahead is blocked,
        /// picks the clearest of left, right and up, and keeps that choice for a moment so the
        /// plane does not hesitate between two ways out.
        /// </summary>
        private void UpdateEscape()
        {
            if (escape != Escape.None && Time.time < escapeUntil)
            {
                return;
            }

            float range = Mathf.Max(plane.ForwardSpeed, 1f) * lookAheadTime;
            if (ClearDistance(transform.forward, range) >= range)
            {
                escape = Escape.None;
                return;
            }

            float left = ClearDistance(Quaternion.AngleAxis(-avoidCheckAngle, Vector3.up) * transform.forward, range);
            float right = ClearDistance(Quaternion.AngleAxis(avoidCheckAngle, Vector3.up) * transform.forward, range);
            float up = ClearDistance(Quaternion.AngleAxis(-avoidCheckAngle, transform.right) * transform.forward, range);

            escape = up >= left && up >= right ? Escape.Up : left >= right ? Escape.Left : Escape.Right;
            escapeUntil = Time.time + avoidCommitTime;
        }

        /// <summary>How far the plane could fly in <paramref name="direction"/> before hitting something, up to <paramref name="range"/>.</summary>
        private float ClearDistance(Vector3 direction, float range)
        {
            // Start in front of the nose so the check never hits the plane itself.
            Vector3 origin = transform.position + transform.forward * (avoidCheckRadius + 6f);
            return Physics.SphereCast(origin, avoidCheckRadius, direction, out RaycastHit hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.distance
                : range;
        }

        /// <summary>Bank angle in degrees: positive with the right wing down.</summary>
        private float BankAngle()
        {
            return Mathf.Asin(Mathf.Clamp(-transform.right.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        private void OnDrawGizmosSelected()
        {
            if (circuit != null && circuit.Count > 0 && Application.isPlaying)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position, Target);
            }
        }
    }
}
