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
        public const int ObservationSize = 32;

        // Scales that bring the observations to roughly -1..1, as ML-Agents recommends.
        private const float SpeedScale = 200f;
        private const float AltitudeScale = 500f;
        private const float DistanceScale = 2000f;
        private const float AngleOfAttackScale = 30f;
        private const float LoadFactorScale = 9f;

        /// <summary>Throttle lever change per second with the trigger fully pressed, like PlayerPlaneInput.</summary>
        private const float HeuristicThrottleRate = 0.5f;

        [Tooltip("What the agent flies towards and fights. Set by the training arena or the scene.")]
        [SerializeField] private Transform target;

        [Tooltip("Player controls (PlaneControls) for the heuristic, to fly the agent by hand. Optional.")]
        [SerializeField] private InputActionAsset heuristicControls;

        private InputActionMap heuristicMap;
        private float heuristicThrottle;

        private PlaneController plane;
        private Rigidbody body;
        private ThreatWarning threats;
        private MachineGun gun;
        private MissileLauncher missiles;
        private FlareDispenser flares;

        // For the load factor, measured from the change in velocity between two observations.
        private Vector3 lastVelocity;
        private float lastObservationTime = -1f;

        /// <summary>What the agent flies towards and fights, or null.</summary>
        public Transform Target
        {
            get => target;
            set => target = value;
        }

        // Runs before Agent.OnEnable reads the Behavior Parameters.
        protected override void Awake()
        {
            BehaviorParameters behavior = GetComponent<BehaviorParameters>();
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
        }

        public override void OnEpisodeBegin()
        {
            // A new episode can start with the plane somewhere else at another speed, so the load
            // factor starts again from 1 instead of reading that jump as a turn.
            lastObservationTime = -1f;
        }

        /// <summary>
        /// 32 values, all roughly between -1 and 1:
        /// own flight state (12), the target (12), threats (4) and weapons (4).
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
                heuristicMap = heuristicControls.FindActionMap("Flight", throwIfNotFound: true);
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
