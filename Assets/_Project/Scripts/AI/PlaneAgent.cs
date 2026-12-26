using FlightSimulator.Combat;
using FlightSimulator.Flight;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Sensors;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlightSimulator.AI
{
    /// <summary>
    /// ML-Agents pilot. Like the player's input and the scripted pilots, it only fills the
    /// PlaneController's <see cref="PlaneInput"/> (Strategy): the flight model, the weapons and
    /// the flares do not know a neural network is flying.
    ///
    /// It sets up its own <see cref="BehaviorParameters"/> (behavior name, observation size and
    /// actions) from the constants below, so the numbers the code uses and the ones the trainer
    /// sees can never get out of step.
    /// </summary>
    [RequireComponent(typeof(PlaneController), typeof(BehaviorParameters))]
    public class PlaneAgent : Agent
    {
        /// <summary>Must match the behavior name in Training/PlaneAgent.yaml.</summary>
        public const string BehaviorName = "PlaneAgent";

        /// <summary>Number of values added in <see cref="CollectObservations"/>.</summary>
        public const int ObservationSize = 45;

        // Scales that bring the observations to roughly -1..1, as ML-Agents recommends.
        private const float SpeedScale = 200f;
        private const float AltitudeScale = 500f;
        private const float DistanceScale = 2000f;
        private const float AngleOfAttackScale = 30f;
        private const float LoadFactorScale = 9f;

        /// <summary>How far the obstacle rays look, in metres: about five seconds at combat speed.</summary>
        private const float RayLength = 800f;

        /// <summary>
        /// Directions of the obstacle rays in the plane's own axes: straight ahead, a little up and
        /// down, further down, and two to each side. One more ray follows the velocity, where the
        /// plane is really going.
        /// </summary>
        private static readonly Vector3[] RayDirections =
        {
            Vector3.forward,
            Quaternion.Euler(-15f, 0f, 0f) * Vector3.forward,
            Quaternion.Euler(15f, 0f, 0f) * Vector3.forward,
            Quaternion.Euler(35f, 0f, 0f) * Vector3.forward,
            Quaternion.Euler(0f, -25f, 0f) * Vector3.forward,
            Quaternion.Euler(0f, 25f, 0f) * Vector3.forward,
            Quaternion.Euler(0f, -50f, 0f) * Vector3.forward,
            Quaternion.Euler(0f, 50f, 0f) * Vector3.forward,
        };

        /// <summary>Throttle lever change per second with the trigger fully pressed, like PlayerPlaneInput.</summary>
        private const float HeuristicThrottleRate = 0.5f;

        [Tooltip("What the agent flies towards and fights. Set by the training arena or the scene.")]
        [SerializeField] private Transform target;

        [Tooltip("Centre of the area the agent fights in. Set by the training arena; without it the agent keeps the place where it first appeared.")]
        [SerializeField] private Transform home;

        [Tooltip("Player controls (PlaneControls) for the heuristic, to fly the agent by hand. Optional.")]
        [SerializeField] private InputActionAsset heuristicControls;

        private InputActionMap heuristicMap;
        private float heuristicThrottle;

        private BehaviorParameters behavior;
        private PlaneController plane;
        private Rigidbody body;
        private ThreatWarning threats;
        private MachineGun gun;
        private MissileLauncher missiles;
        private FlareDispenser flares;

        // For the load factor, measured from the change in velocity between two observations.
        private Vector3 lastVelocity;
        private float lastObservationTime = -1f;

        // Where the agent first appeared, the home when none is set.
        private Vector3 spawnPosition;

        // Reused by the obstacle rays, which may also cross the plane's own colliders.
        private readonly RaycastHit[] rayHits = new RaycastHit[16];

        /// <summary>Centre of the area the agent fights in, or null to use the place where it first appeared.</summary>
        public Transform Home
        {
            get => home;
            set => home = value;
        }

        /// <summary>What the agent flies towards and fights, or null.</summary>
        public Transform Target
        {
            get => target;
            set => target = value;
        }

        // Runs before Agent.OnEnable reads the Behavior Parameters.
        protected override void Awake()
        {
            behavior = GetComponent<BehaviorParameters>();
            behavior.BehaviorName = BehaviorName;
            behavior.BrainParameters.VectorObservationSize = ObservationSize;
            behavior.BrainParameters.NumStackedVectorObservations = 1;
            behavior.BrainParameters.ActionSpec = new ActionSpec(ContinuousActions, new[] { 2, 2, 2 });
            base.Awake();
        }

        public override void Initialize()
        {
            plane = GetComponent<PlaneController>();
            body = GetComponent<Rigidbody>();
            threats = GetComponent<ThreatWarning>();
            gun = GetComponent<MachineGun>();
            missiles = GetComponent<MissileLauncher>();
            flares = GetComponent<FlareDispenser>();
            spawnPosition = transform.position;

            TargetLock targetLock = GetComponent<TargetLock>();
            if (targetLock != null)
            {
                targetLock.Ignore = IsWingman;
            }
        }

        /// <summary>
        /// True for another agent of the same team. The target lock skips wingmen, or an agent
        /// would lock on to the one flying in front of it and shoot it down with a missile. When the
        /// planes have a <see cref="Team"/> that decides instead, and the lock already looks at it.
        /// </summary>
        private bool IsWingman(Health other)
        {
            if (GetComponent<Team>() != null)
            {
                return false;
            }

            PlaneAgent agent = other.GetComponent<PlaneAgent>();
            return agent != null && agent != this && agent.behavior.TeamId == behavior.TeamId;
        }

        public override void OnEpisodeBegin()
        {
            // A new episode can start with the plane somewhere else at another speed, so the load
            // factor starts again from 1 instead of reading that jump as a turn.
            lastObservationTime = -1f;
        }

        /// <summary>
        /// 45 values, all roughly between -1 and 1:
        /// own flight state (12), the target (12), home (4), obstacles (9), threats (4) and weapons (4).
        /// Directions are in the plane's own axes, so the same situation looks the same
        /// whichever way the plane is heading.
        /// </summary>
        public override void CollectObservations(VectorSensor sensor)
        {
            // Own flight state (12).
            Vector3 localVelocity = transform.InverseTransformDirection(body.linearVelocity);
            sensor.AddObservation(Mathf.Clamp(plane.ForwardSpeed / SpeedScale, -1f, 2f));
            sensor.AddObservation(Mathf.Clamp(body.linearVelocity.y / SpeedScale, -1f, 1f));
            sensor.AddObservation(Mathf.Clamp(plane.Altitude / AltitudeScale, -1f, 2f));
            sensor.AddObservation(plane.Pitch / 90f);
            sensor.AddObservation(plane.Roll / 180f);
            sensor.AddObservation(transform.InverseTransformDirection(body.angularVelocity) / Mathf.PI);
            sensor.AddObservation(plane.IsStalled);
            sensor.AddObservation(Mathf.Clamp(localVelocity.y / SpeedScale, -1f, 1f));
            // With real aerodynamics how hard the plane can turn depends on these two: the wing
            // stops lifting past the stall angle, and the airframe stops at 9 g.
            sensor.AddObservation(Mathf.Clamp(plane.AngleOfAttack / AngleOfAttackScale, -2f, 2f));
            sensor.AddObservation(Mathf.Clamp(MeasureLoadFactor() / LoadFactorScale, -1f, 1.5f));

            // The target (12): whether there is one, where it is and how it moves, in our own axes.
            AddTargetObservations(sensor);

            // Home (4): which way and how far the centre of the fight is. Without it the edge of a
            // training arena is a wall the agent cannot see, and it learns to circle slowly so as
            // never to reach it.
            Vector3 toHome = HomePosition() - transform.position;
            toHome.y = 0f;
            sensor.AddObservation(toHome.sqrMagnitude > 1f ? transform.InverseTransformDirection(toHome.normalized) : Vector3.zero);
            sensor.AddObservation(Mathf.Clamp(toHome.magnitude / DistanceScale, 0f, 2f));

            // Obstacles (9): how far the nearest thing is along each ray, 1 when the way is clear.
            // Buildings, the ground and other planes all count, so the agent can see a skyscraper
            // or its wingman coming instead of learning only from crashing into them.
            foreach (Vector3 direction in RayDirections)
            {
                sensor.AddObservation(ClearDistance(transform.TransformDirection(direction)));
            }

            Vector3 velocity = body.linearVelocity;
            sensor.AddObservation(velocity.sqrMagnitude > 1f ? ClearDistance(velocity.normalized) : 1f);

            // Threats (4), from the same ThreatWarning the HUD reads.
            bool hasThreats = threats != null;
            sensor.AddObservation(hasThreats && threats.IsBeingLocked);
            sensor.AddObservation(hasThreats && threats.IsLocked);
            sensor.AddObservation(hasThreats ? Mathf.Min(threats.IncomingMissiles, 3) / 3f : 0f);
            sensor.AddObservation(hasThreats && threats.IncomingMissiles > 0
                ? Mathf.Clamp01(threats.ClosestMissileDistance / DistanceScale)
                : 1f);

            // Weapons (4): gun heat, missiles and flares left, as fractions.
            sensor.AddObservation(gun != null ? gun.Heat : 0f);
            sensor.AddObservation(gun != null && gun.IsOverheated);
            sensor.AddObservation(missiles != null && missiles.MaxAmmo > 0 ? (float)missiles.Ammo / missiles.MaxAmmo : 0f);
            sensor.AddObservation(flares != null && flares.MaxCount > 0 ? (float)flares.Count / flares.MaxCount : 0f);
        }

        private void AddTargetObservations(VectorSensor sensor)
        {
            if (target == null)
            {
                sensor.AddObservation(false);
                sensor.AddObservation(Vector3.zero);
                sensor.AddObservation(1f);
                sensor.AddObservation(Vector3.zero);
                sensor.AddObservation(Vector3.zero);
                sensor.AddObservation(0f);
                return;
            }

            Vector3 toTarget = target.position - transform.position;
            Rigidbody targetBody = target.GetComponent<Rigidbody>();
            Vector3 targetVelocity = targetBody != null ? targetBody.linearVelocity : Vector3.zero;

            sensor.AddObservation(true);
            sensor.AddObservation(transform.InverseTransformDirection(toTarget.normalized));
            sensor.AddObservation(Mathf.Clamp01(toTarget.magnitude / DistanceScale));
            sensor.AddObservation(Vector3.ClampMagnitude(transform.InverseTransformDirection(targetVelocity - body.linearVelocity) / SpeedScale, 1f));

            // Which way the target points, in our axes, and how straight at us: 1 when we are
            // dead ahead of it. Behind its tail is where to be; in front of its nose is where not to.
            sensor.AddObservation(transform.InverseTransformDirection(target.forward));
            sensor.AddObservation(Vector3.Dot(target.forward, -toTarget.normalized));
        }

        /// <summary>
        /// Distance to the nearest obstacle along a world direction, as a fraction of the ray length:
        /// 1 when nothing is in the way. The plane's own colliders and triggers are left out.
        /// </summary>
        private float ClearDistance(Vector3 direction)
        {
            int hits = Physics.RaycastNonAlloc(transform.position, direction, rayHits, RayLength,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = RayLength;
            for (int i = 0; i < hits; i++)
            {
                if (rayHits[i].rigidbody != body && rayHits[i].distance < nearest)
                {
                    nearest = rayHits[i].distance;
                }
            }

            return nearest / RayLength;
        }

        /// <summary>The home's position, or where the agent first appeared when it has none.</summary>
        private Vector3 HomePosition()
        {
            return home != null ? home.position : spawnPosition;
        }

        /// <summary>
        /// The load factor in g since the last observation, from the change in velocity: 1 in
        /// level flight, 9 in the hardest turn. 1 on the first observation, with nothing to compare.
        /// </summary>
        private float MeasureLoadFactor()
        {
            float now = Time.fixedTime;
            Vector3 velocity = body.linearVelocity;
            float loadFactor = lastObservationTime < 0f
                ? 1f
                : Aerodynamics.LoadFactor(velocity - lastVelocity, now - lastObservationTime, transform.up, Physics.gravity);
            lastVelocity = velocity;
            lastObservationTime = now;
            return loadFactor;
        }

        /// <summary>
        /// Continuous actions 0-3: pitch, roll, yaw and throttle, all from -1 to 1 (throttle is
        /// mapped to 0..1). Discrete branches 0-2: fire gun, fire missile and drop flares, each
        /// 0 (no) or 1 (yes). The launcher and the dispenser fire on the press, so the agent has
        /// to let go and press again to fire another missile, like the player.
        /// </summary>
        public override void OnActionReceived(ActionBuffers actions)
        {
            PlaneInput input = plane.Input;

            // A crashed plane (flight model off) has nothing left to fly.
            if (!plane.enabled)
            {
                input.ReleaseControls();
                return;
            }

            ActionSegment<float> continuous = actions.ContinuousActions;
            input.Pitch = continuous[0];
            input.Roll = continuous[1];
            input.Yaw = continuous[2];
            input.Throttle = (continuous[3] + 1f) * 0.5f;

            ActionSegment<int> discrete = actions.DiscreteActions;
            input.FireGun = discrete[0] == 1;
            input.FireMissile = discrete[1] == 1;
            input.DropFlares = discrete[2] == 1;
        }

        /// <summary>
        /// Flies the agent by hand with the player's controls (Behavior Type = Heuristic Only),
        /// to check that the observations and actions make sense before training.
        /// The throttle works like the player's lever: the triggers move it and it stays put.
        /// </summary>
        public override void Heuristic(in ActionBuffers actionsOut)
        {
            ActionSegment<float> continuous = actionsOut.ContinuousActions;
            ActionSegment<int> discrete = actionsOut.DiscreteActions;
            if (heuristicMap == null)
            {
                return;
            }

            heuristicThrottle = Mathf.Clamp01(heuristicThrottle + Read("Throttle") * HeuristicThrottleRate * DecisionPeriodSeconds());
            continuous[0] = Read("Pitch");
            continuous[1] = Read("Roll");
            continuous[2] = Read("Yaw");
            continuous[3] = heuristicThrottle * 2f - 1f;

            discrete[0] = heuristicMap.FindAction("FireGun").IsPressed() ? 1 : 0;
            discrete[1] = heuristicMap.FindAction("FireMissile").IsPressed() ? 1 : 0;
            discrete[2] = heuristicMap.FindAction("Flares").IsPressed() ? 1 : 0;
        }

        private float Read(string actionName)
        {
            return heuristicMap.FindAction(actionName).ReadValue<float>();
        }

        /// <summary>
        /// Seconds between two decisions. Heuristic runs once per decision, not per frame, so the
        /// throttle lever moves by this time to keep the same speed as the player's.
        /// </summary>
        private float DecisionPeriodSeconds()
        {
            DecisionRequester requester = GetComponent<DecisionRequester>();
            int period = requester != null ? requester.DecisionPeriod : 1;
            return period * Time.fixedDeltaTime;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (heuristicControls != null)
            {
                // A copy of its own: the player flies with the one in the asset, and an AI plane that
                // leaves the match must not switch it off.
                heuristicMap ??= heuristicControls.FindActionMap("Flight", throwIfNotFound: true).Clone();
                heuristicMap.Enable();
            }
        }

        protected override void OnDisable()
        {
            heuristicMap?.Disable();
            base.OnDisable();
        }

        /// <summary>Continuous actions: pitch, roll, yaw and throttle.</summary>
        private const int ContinuousActions = 4;
    }
}
