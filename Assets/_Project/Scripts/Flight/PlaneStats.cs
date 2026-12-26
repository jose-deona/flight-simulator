using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Tuning values for a plane model. Stored as an asset so different planes
    /// (player fighter, enemy variants) share the same code with different numbers,
    /// and so they can be tweaked in the Inspector without touching code.
    /// </summary>
    [CreateAssetMenu(fileName = "PlaneStats", menuName = "Flight Simulator/Plane Stats")]
    public class PlaneStats : ScriptableObject
    {
        [Header("Mass and engine")]
        [Tooltip("Rigidbody mass in kilograms.")]
        [SerializeField, Min(1f)] private float mass = 9000f;

        [Tooltip("Engine force in newtons at full throttle.")]
        [SerializeField, Min(0f)] private float maxThrust = 120000f;

        [Header("Flight model")]
        [Tooltip("Arcade: fixed turn rates, the plane goes where it points. Aerodynamic: lift and drag from the speed and " +
                 "the angle of attack, flown through a fly-by-wire computer, with the numbers under Airframe.")]
        [SerializeField] private FlightModelKind model = FlightModelKind.Arcade;

        [Tooltip("Wing, drag, engine and flight computer of the aerodynamic model. Not used by the arcade model.")]
        [SerializeField] private Airframe airframe = new Airframe();

        [Header("Arcade aerodynamics")]
        [Tooltip("Lift force in newtons per (m/s)^2 of forward speed, flying with the nose along the direction of travel.")]
        [SerializeField, Min(0f)] private float liftCoefficient = 14f;

        [Tooltip("Drag force in newtons per (m/s)^2, against the direction of travel. Sets the top speed.")]
        [SerializeField, Min(0f)] private float dragCoefficient = 2f;

        [Tooltip("Extra drag force in newtons per (m/s)^2 with the air brake fully open.")]
        [SerializeField, Min(0f)] private float airBrakeDragCoefficient = 4.5f;

        [Tooltip("Below this forward speed (m/s) the wings stop producing enough lift: the plane stalls.")]
        [SerializeField, Min(0f)] private float stallSpeed = 45f;

        [Header("Arcade handling")]
        [Tooltip("Pitch rotation speed in degrees per second at full stick.")]
        [SerializeField, Min(0f)] private float pitchRate = 60f;

        [Tooltip("Roll rotation speed in degrees per second at full stick.")]
        [SerializeField, Min(0f)] private float rollRate = 180f;

        [Tooltip("Yaw rotation speed in degrees per second at full rudder.")]
        [SerializeField, Min(0f)] private float yawRate = 20f;

        [Tooltip("Tail fin effect: how quickly the nose swings towards where the plane is moving when it slips sideways, " +
                 "in 1/s. This is what makes a banked plane turn. 0 disables it.")]
        [SerializeField, Min(0f)] private float yawStability = 4f;

        [Tooltip("How quickly the direction of travel turns to where the nose points, in 1/s, keeping the speed. " +
                 "Arcade handling: higher makes the plane go where it points sooner. 0 leaves it to lift alone.")]
        [SerializeField, Min(0f)] private float velocityAlignment = 2f;

        public float Mass => mass;
        public FlightModelKind Model => model;
        public Airframe Airframe => airframe;
        public float MaxThrust => maxThrust;
        public float LiftCoefficient => liftCoefficient;
        public float DragCoefficient => dragCoefficient;
        public float AirBrakeDragCoefficient => airBrakeDragCoefficient;
        public float StallSpeed => stallSpeed;
        public float PitchRate => pitchRate;
        public float RollRate => rollRate;
        public float YawRate => yawRate;
        public float YawStability => yawStability;
        public float VelocityAlignment => velocityAlignment;
    }
}
