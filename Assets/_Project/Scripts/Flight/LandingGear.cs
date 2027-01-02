using FlightSimulator.Model;
using FlightSimulator.Settings;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Wheels for a plane that takes off and lands: three legs that go up and down, and what they do on the ground.
    /// They roll forwards but not sideways, steer with the rudder or the stick, brake with the air brake and lower the
    /// nose after the touchdown.
    ///
    /// The planes that only fight have none. Add it before the plane wakes up, because the flight model looks then for
    /// the point the plane sits on. The button of the flares moves it, as a plane with wheels carries no weapons. With
    /// the easy controls it goes up and down on its own.
    /// </summary>
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(PlaneController), typeof(Rigidbody))]
    public class LandingGear : MonoBehaviour, IRespawnable
    {
        /// <summary>Metres from the middle of the plane down to the ground it stands on.</summary>
        public const float Height = 1.65f;

        private const float MainSide = 1.05f;
        private const float MainBack = -0.75f;
        private const float NoseFront = 2.75f;
        private const float WheelBase = NoseFront - MainBack;

        /// <summary>Seconds it takes to go up or down.</summary>
        private const float TravelTime = 2.2f;

        /// <summary>How far down it has to be to hold the plane.</summary>
        private const float SolidFrom = 0.95f;

        /// <summary>Slowing down, in m/s²: rolling, and with the brakes on. And how hard the tyres hold sideways.</summary>
        private const float RollingDrag = 0.15f;
        private const float BrakeDrag = 4.5f;
        private const float SideGrip = 8f;

        /// <summary>Most the nose wheel turns, in degrees, and the hardest turn on the ground, in m/s².</summary>
        private const float MaxSteer = 40f;
        private const float MaxTurn = 3.5f;
        private const float SteerRate = 2.5f;

        /// <summary>Nose up that would scrape the tail, in degrees.</summary>
        private const float MaxGroundPitch = 13f;

        /// <summary>How fast the nose comes down and the wings level on the ground, in 1/s, and its limit in degrees per second.</summary>
        private const float SettleRate = 2f;
        private const float MaxSettleRate = 8f;

        /// <summary>A stick moved less than this does not lift the nose.</summary>
        private const float StickCentre = 0.05f;

        /// <summary>How firmly the plane is brought to the turn it should have, in 1/s, and the most it pushes, in rad/s².</summary>
        private const float TurnGain = 10f;
        private const float MaxTurnPush = 3f;

        /// <summary>Half the height of a wheel, and how far off the ground it still counts as rolling, in metres.</summary>
        private const float WheelRadius = 0.15f;
        private const float BounceHeight = 0.2f;

        /// <summary>Drag of the legs in the air, in N for each (m/s)².</summary>
        private const float LegDrag = 0.6f;

        /// <summary>With the easy controls, it is down under this height, in metres, and this speed, in m/s.</summary>
        private const float AutomaticHeight = 60f;
        private const float AutomaticSpeed = 115f;

        private PlaneController plane;
        private PlaneCrash crash;
        private Rigidbody body;
        private LandingGearModel model;
        private PhysicsMaterial tyre;
        private BoxCollider[] wheels;
        private bool wasPressed;
        private float steer;

        /// <summary>True from the moment it is told to go down until it is told to go up.</summary>
        public bool IsDown { get; private set; } = true;

        /// <summary>From 0, up and out of sight, to 1, down and locked.</summary>
        public float Extension { get; private set; } = 1f;

        /// <summary>True while it is down and carries the plane.</summary>
        public bool IsOnWheels => plane.enabled && Extension >= SolidFrom && plane.IsGrounded;

        /// <summary>The point of the plane that touches the ground first.</summary>
        public Vector3 WheelsPosition => transform.TransformPoint(new Vector3(0f, -Height, MainBack));

        /// <summary>The runway where the easy controls land, if any: on the way down to it the wheels come out on their own.</summary>
        public City.Runway Runway { get; set; }

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            crash = GetComponent<PlaneCrash>();
            body = GetComponent<Rigidbody>();

            // The wheels hold the plane but must not change how it turns in the air. The plane takes its real mass when it
            // wakes up, which may be after this, and its inertia has to go with that mass or any touch would spin it.
            if (plane.Stats != null)
            {
                body.mass = plane.Stats.Mass;
            }

            Vector3 centreOfMass = body.centerOfMass;
            Vector3 inertia = body.inertiaTensor;
            Quaternion inertiaRotation = body.inertiaTensorRotation;

            model = new LandingGearModel(transform, GetComponent<PlaneModel>(), MainSide, MainBack, NoseFront, Height);
            tyre = new PhysicsMaterial("Tyre") { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };
            wheels = new[] { AddWheel(-MainSide, MainBack), AddWheel(MainSide, MainBack), AddWheel(0f, NoseFront) };

            body.centerOfMass = centreOfMass;
            body.inertiaTensor = inertia;
            body.inertiaTensorRotation = inertiaRotation;
        }

        private void OnEnable()
        {
            if (crash != null)
            {
                crash.Crashed += OnCrashed;
            }
        }

        private void OnDisable()
        {
            if (crash != null)
            {
                crash.Crashed -= OnCrashed;
            }
        }

        private void OnDestroy()
        {
            model?.Destroy();
            Destroy(tyre);
        }

        /// <summary>Tells it to go down or up. On the ground it stays as it is.</summary>
        public void Move(bool down)
        {
            if (!plane.IsGrounded)
            {
                IsDown = down;
            }
        }

        public void OnRespawn()
        {
            IsDown = true;
            steer = 0f;
            Show(1f);
        }

        private void Update()
        {
            if (!plane.enabled)
            {
                return;
            }

            bool isPressed = plane.Input.DropFlares;
            if (GameSettings.EasyControls)
            {
                Move(ShouldBeDown());
            }
            else if (isPressed && !wasPressed)
            {
                Move(!IsDown);
            }

            wasPressed = isPressed;
            Show(Mathf.MoveTowards(Extension, IsDown ? 1f : 0f, Time.deltaTime / TravelTime));
        }

        // After the flight model of the same step, which knows nothing about wheels.
        private void FixedUpdate()
        {
            // The flight model has already flown this step with what the wheels said in the last one.
            bool wasOnGround = plane.HasWheelsOnGround;
            plane.HasWheelsOnGround = plane.enabled && Extension >= SolidFrom && TouchesGround();
            if (!plane.enabled)
            {
                return;
            }

            if (wasOnGround)
            {
                Roll(Time.fixedDeltaTime);
                Turn(Time.fixedDeltaTime);
                return;
            }

            Vector3 velocity = body.linearVelocity;
            body.AddForce(-velocity * (velocity.magnitude * LegDrag * Extension), ForceMode.Force);
        }

        private bool TouchesGround()
        {
            foreach (BoxCollider wheel in wheels)
            {
                // From inside the wheel, so the ray does not hit the wheel itself.
                if (Physics.Raycast(wheel.transform.position, Vector3.down, out RaycastHit hit, WheelRadius + BounceHeight,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.rigidbody != body)
                {
                    return true;
                }
            }

            return false;
        }

        private void Roll(float deltaTime)
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 velocity = body.linearVelocity;
            float sideways = Vector3.Dot(velocity, right);
            float ahead = Vector3.Dot(velocity, forward);
            float slowing = (RollingDrag + BrakeDrag * plane.Input.AirBrake) * deltaTime;
            velocity -= right * Mathf.Clamp(sideways, -SideGrip * deltaTime, SideGrip * deltaTime);
            velocity -= forward * Mathf.Clamp(ahead, -slowing, slowing);
            body.linearVelocity = velocity;
        }

        private void Turn(float deltaTime)
        {
            PlaneInput input = plane.Input;
            float speed = plane.ForwardSpeed;
            steer = Mathf.MoveTowards(steer, Mathf.Clamp(input.Yaw + input.Roll, -1f, 1f), SteerRate * deltaTime);
            float limit = MaxTurn / Mathf.Max(Mathf.Abs(speed), 1f);

            Vector3 turn = transform.InverseTransformDirection(body.angularVelocity);
            turn.y = Mathf.Clamp(speed / WheelBase * Mathf.Tan(steer * MaxSteer * Mathf.Deg2Rad), -limit, limit);

            Airframe airframe = plane.Stats.Airframe;
            float authority = Mathf.Clamp01(speed / airframe.ControlSpeed);
            bool isPulling = input.Pitch > StickCentre && authority >= 1f;
            if (isPulling)
            {
                // The nose lifts as fast as on a plane without wheels, until the tail is close to the ground.
                turn.x = plane.Pitch < MaxGroundPitch ? -input.Pitch * airframe.GroundPitchRate * Mathf.Deg2Rad : 0f;
            }

            body.angularVelocity = transform.TransformDirection(turn);
            if (isPulling)
            {
                Vector3 mainWheels = transform.InverseTransformDirection(WheelsPosition - body.worldCenterOfMass);
                body.linearVelocity += transform.TransformDirection(Aerodynamics.PivotVelocity(turn, mainWheels,
                    transform.InverseTransformDirection(body.linearVelocity), transform.InverseTransformDirection(Physics.gravity)));
            }

            // For the rest, nose and wings are pushed and not set: the weight on the three wheels is what settles them, and a
            // turn set at every step would fight with what the ground does to each wheel and make the plane jump.
            var push = new Vector3(isPulling ? 0f : Push(Settle(plane.Pitch) - turn.x), 0f, Push(Settle(plane.Roll) - turn.z));
            body.AddRelativeTorque(push, ForceMode.Acceleration);
        }

        private static float Push(float missing)
        {
            return Mathf.Clamp(missing * TurnGain, -MaxTurnPush, MaxTurnPush);
        }

        /// <summary>The rotation, in radians per second, that takes an angle in degrees back to 0.</summary>
        private static float Settle(float angle)
        {
            return Mathf.Clamp(angle * SettleRate, -MaxSettleRate, MaxSettleRate) * Mathf.Deg2Rad;
        }

        private bool ShouldBeDown()
        {
            return transform.position.y < AutomaticHeight && plane.ForwardSpeed < AutomaticSpeed
                || Runway != null && Runway.ApproachFrom(transform.position).IsComingIn(transform.position, body.linearVelocity);
        }

        private void OnCrashed(PlaneCrash crashed)
        {
            plane.HasWheelsOnGround = false;
            Show(0f);
        }

        private void Show(float extension)
        {
            Extension = extension;
            model.Show(extension);
            foreach (BoxCollider wheel in wheels)
            {
                wheel.enabled = extension >= SolidFrom;
            }
        }

        /// <summary>The colliders hang from the plane and not from the legs, which turn as they fold.</summary>
        private BoxCollider AddWheel(float side, float forward)
        {
            var go = new GameObject("Wheel Contact") { layer = gameObject.layer };
            go.transform.SetParent(model.Root, false);
            go.transform.localPosition = new Vector3(side, -Height + WheelRadius, forward);
            var wheel = go.AddComponent<BoxCollider>();
            wheel.size = new Vector3(0.25f, 2f * WheelRadius, 2f * WheelRadius);
            wheel.sharedMaterial = tyre;
            return wheel;
        }
    }
}
