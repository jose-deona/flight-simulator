using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.AI
{
    /// <summary>
    /// Scripted pilot that flies a plane around a <see cref="WaypointCircuit"/>.
    /// Like the player's input and the future ML-Agents pilot, it only fills the
    /// PlaneController's <see cref="PlaneInput"/>: the flight model does not know who flies it.
    ///
    /// It flies the way a person would with this flight model: it works out the direction it wants
    /// to go in, towards the next waypoint or around a building, rolls until that direction is
    /// above the cockpit and pulls the stick. The throttle keeps a cruise speed.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class WaypointPilot : MonoBehaviour
    {
        [Tooltip("Route to fly. Several planes can share one circuit.")]
        [SerializeField] private WaypointCircuit circuit;

        [Tooltip("Distance (m) at which a waypoint counts as reached and the next one becomes the target.")]
        [SerializeField, Min(1f)] private float arrivalRadius = 120f;

        [Tooltip("The pilot flies along the line between two waypoints, aiming at the point of it this far ahead (m). Shorter sticks closer to the line.")]
        [SerializeField, Min(10f)] private float aimAhead = 200f;

        [Header("Turning")]
        [Tooltip("How far the stick is pulled at most to turn along the route (0 to 1). To dodge it is pulled all the way.")]
        [SerializeField, Range(0.1f, 1f)] private float routePull = 0.6f;

        [Tooltip("Degrees off the wanted direction from which the plane rolls all the way into the turn. Closer to it, it levels its wings.")]
        [SerializeField, Range(1f, 90f)] private float fullBankError = 20f;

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

        [Tooltip("Radius (m) of the checks, roughly the plane's half wingspan plus a margin.")]
        [SerializeField, Min(0.5f)] private float avoidCheckRadius = 10f;

        [Tooltip("Seconds between two checks.")]
        [SerializeField, Min(0f)] private float avoidCheckInterval = 0.1f;

        [Tooltip("Radius (m) of the tightest turn the pilot counts on to get around a building.")]
        [SerializeField, Min(0f)] private float turnRadius = 130f;

        [Tooltip("Seconds the plane takes to roll into that turn.")]
        [SerializeField, Min(0f)] private float turnDelay = 0.4f;

        [Header("Speed")]
        [Tooltip("Forward speed to hold, in m/s. Keep it well above the plane's stall speed.")]
        [SerializeField, Min(0f)] private float cruiseSpeed = 90f;

        [Tooltip("Throttle change per m/s of speed error.")]
        [SerializeField, Min(0f)] private float throttleGain = 0.05f;

        /// <summary>Most it aims to one side of the nose, in degrees, so that it turns level instead of rolling over the top.</summary>
        private const float MaxHeadingChange = 70f;

        /// <summary>Degrees off the route that a way out with all the room is worth over one with none.</summary>
        private const float RoomWeight = 400f;

        /// <summary>Most the stick is pushed, which is little: a pilot rolls and pulls instead.</summary>
        private const float MaxPush = 0.3f;

        /// <summary>Turns the pilot considers to get around something, in degrees to either side of the nose.</summary>
        private static readonly float[] DodgeTurns = { 0f, 15f, -15f, 30f, -30f, 50f, -50f, 70f, -70f };

        /// <summary>Climbs the pilot considers to get over something, in degrees, besides the one of the route.</summary>
        private static readonly float[] DodgeClimbs = { 25f, 50f };

        private PlaneController plane;
        private int targetIndex;
        private Rigidbody body;

        /// <summary>Direction the pilot is steering to, and whether it is to dodge something instead of along the route.</summary>
        private Vector3 heading;
        private bool isDodging;
        private float nextCheck;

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
            body = GetComponent<Rigidbody>();

            if (circuit == null || circuit.Count == 0)
            {
                Debug.LogError($"{name}: WaypointPilot needs a WaypointCircuit with at least one waypoint.", this);
                enabled = false;
            }
        }

        private void Start()
        {
            targetIndex = circuit.Closest(transform.position);
            heading = transform.forward;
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

            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + avoidCheckInterval;
                ChooseHeading();
            }

            PlaneInput input = plane.Input;
            SteerTowards(heading, input);
            input.Yaw = 0f;
            input.Throttle = Mathf.Clamp01(input.Throttle + (cruiseSpeed - plane.ForwardSpeed) * throttleGain * Time.deltaTime);
        }

        /// <summary>
        /// Rolls until <paramref name="direction"/> is above the cockpit, where the elevator turns the plane
        /// best, and pulls. The wings go back to level as the nose gets there.
        /// </summary>
        private void SteerTowards(Vector3 direction, PlaneInput input)
        {
            float error = Vector3.Angle(transform.forward, direction);
            Vector3 offNose = Vector3.ProjectOnPlane(direction, transform.forward).normalized;
            Vector3 wantedUp = Vector3.Slerp(Vector3.up, offNose, error / fullBankError);

            // Positive when the plane has to roll to the left, so the stick goes the other way.
            float rollError = Vector3.SignedAngle(transform.up, Vector3.ProjectOnPlane(wantedUp, transform.forward), transform.forward);
            input.Roll = Mathf.Clamp(-rollError * rollGain, -1f, 1f);

            // Angle from the nose to the wanted direction along the plane's own up axis.
            Vector3 local = transform.InverseTransformDirection(direction);
            float pitchError = Mathf.Atan2(local.y, Mathf.Max(local.z, 0f)) * Mathf.Rad2Deg;
            float maxPull = isDodging ? 1f : routePull;
            input.Pitch = Mathf.Clamp(pitchError * pitchGain, -MaxPush, maxPull);
        }

        /// <summary>
        /// Picks where to go now: along the route if the way is clear, and if not the direction with most room
        /// to fly, as close as possible to the route and to the one it was already taking.
        /// </summary>
        private void ChooseHeading()
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            float climb = WantedClimb();
            Vector3 route = RouteDirection(flatForward, climb);
            float range = Mathf.Max(plane.ForwardSpeed, 1f) * lookAheadTime;

            if (ClearDistance(route, range) >= range)
            {
                heading = route;
                isDodging = false;
                return;
            }

            Vector3 previous = heading;
            float best = float.MinValue;
            Consider(climb);
            foreach (float dodgeClimb in DodgeClimbs)
            {
                Consider(dodgeClimb);
            }

            isDodging = true;

            void Consider(float candidateClimb)
            {
                foreach (float turn in DodgeTurns)
                {
                    Vector3 candidate = Direction(flatForward, turn, candidateClimb);

                    // Room to fly counts most: a direction blocked halfway loses to any clear one.
                    float score = ClearDistance(candidate, range) / range * RoomWeight
                        - Vector3.Angle(candidate, route) - Vector3.Angle(candidate, previous) * 0.5f;
                    if (score > best)
                    {
                        best = score;
                        heading = candidate;
                    }
                }
            }
        }

        /// <summary>
        /// Point of the line from the last waypoint to the target that is a little ahead of the plane. Aiming
        /// at it, and not at the target itself, the plane goes back to the line after a turn, so a route
        /// along a street stays over the street.
        /// </summary>
        private Vector3 PointAhead()
        {
            Vector3 from = circuit.GetPoint(targetIndex - 1);
            Vector3 leg = Target - from;
            float length = leg.magnitude;
            if (length < 1f)
            {
                return Target;
            }

            float flown = Vector3.Dot(transform.position - from, leg / length);
            return from + leg / length * Mathf.Clamp(flown + aimAhead, 0f, length);
        }

        /// <summary>Direction along the route, no more than <see cref="MaxHeadingChange"/> to one side.</summary>
        private Vector3 RouteDirection(Vector3 flatForward, float climb)
        {
            // Positive when the target is to the right.
            Vector3 flatToTarget = Vector3.ProjectOnPlane(PointAhead() - transform.position, Vector3.up);
            float headingError = Vector3.SignedAngle(flatForward, flatToTarget, Vector3.up);
            return Direction(flatForward, Mathf.Clamp(headingError, -MaxHeadingChange, MaxHeadingChange), climb);
        }

        /// <summary><paramref name="flatForward"/> turned <paramref name="turn"/> degrees to the right and raised <paramref name="climb"/> degrees.</summary>
        private static Vector3 Direction(Vector3 flatForward, float turn, float climb)
        {
            Vector3 flat = Quaternion.AngleAxis(turn, Vector3.up) * flatForward;
            return Vector3.RotateTowards(flat, climb >= 0f ? Vector3.up : Vector3.down, Mathf.Abs(climb) * Mathf.Deg2Rad, 0f);
        }

        /// <summary>Angle of climb (or dive, if negative) that takes the plane to the target's height, in degrees.</summary>
        private float WantedClimb()
        {
            if (transform.position.y < minimumAltitude)
            {
                return maxClimbAngle;
            }

            return Mathf.Clamp((Target.y - transform.position.y) * climbPerMetre, -maxClimbAngle, maxClimbAngle);
        }

        /// <summary>
        /// How far the plane could fly if it turned to <paramref name="direction"/> now, up to
        /// <paramref name="range"/>. It cannot turn on the spot: it goes on as it was for a stretch, longer the
        /// sharper the turn, and only then flies that way.
        /// </summary>
        private float ClearDistance(Vector3 direction, float range)
        {
            Vector3 course = body.linearVelocity.sqrMagnitude > 1f ? body.linearVelocity.normalized : transform.forward;
            float angle = Vector3.Angle(course, direction);
            float beforeTurn = angle < 1f
                ? 0f
                : turnRadius * Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad) + plane.ForwardSpeed * turnDelay;
            beforeTurn = Mathf.Min(beforeTurn, range);

            // Start in front of the nose so the check never hits the plane itself.
            float nose = avoidCheckRadius + 6f;
            Vector3 position = transform.position;
            if (beforeTurn > nose)
            {
                float straight = FreeDistance(position + course * nose, course, beforeTurn - nose);
                if (straight < beforeTurn - nose)
                {
                    return straight;
                }

                return beforeTurn + FreeDistance(position + course * beforeTurn, direction, range - beforeTurn);
            }

            return FreeDistance(position + course * nose, direction, range);
        }

        /// <summary>Distance from <paramref name="origin"/> to the first solid thing in <paramref name="direction"/>, up to <paramref name="range"/>.</summary>
        private float FreeDistance(Vector3 origin, Vector3 direction, float range)
        {
            return Physics.SphereCast(origin, avoidCheckRadius, direction, out RaycastHit hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.distance
                : range;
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
