using System;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// The numbers behind the aerodynamic flight model: the wing, the drag, the engine
    /// and the fly-by-wire limits. Part of a <see cref="PlaneStats"/> asset, and a plain class
    /// so the flight maths in <see cref="Aerodynamics"/> can be checked outside Unity.
    /// Angles are in degrees, as in the Inspector.
    /// </summary>
    [Serializable]
    public class Airframe
    {
        [Header("Wing")]
        [Tooltip("Wing area in square metres. With the mass it sets how fast the plane has to fly to stay up.")]
        [SerializeField, Min(1f)] private float wingArea = 50f;

        [Tooltip("Lift coefficient gained per radian of angle of attack, before the stall. About 4 for a fighter's short, swept wing.")]
        [SerializeField, Min(0.1f)] private float liftSlope = 4f;

        [Tooltip("Angle of attack at which the wing gives the most lift. Above it the airflow breaks away and the lift falls.")]
        [SerializeField, Range(5f, 40f)] private float stallAngle = 25f;

        [Header("Drag")]
        [Tooltip("Drag coefficient of the plane flying with no lift: skin, shape and stores.")]
        [SerializeField, Min(0f)] private float zeroLiftDrag = 0.03f;

        [Tooltip("Induced drag: extra drag coefficient per lift coefficient squared. This is the drag that makes a hard turn bleed speed.")]
        [SerializeField, Min(0f)] private float inducedDrag = 0.17f;

        [Tooltip("Mach number where the drag starts to climb as the air nears the speed of sound.")]
        [SerializeField, Range(0.5f, 1f)] private float dragRiseMach = 0.85f;

        [Tooltip("Extra drag coefficient past the speed of sound (wave drag).")]
        [SerializeField, Min(0f)] private float waveDrag = 0.04f;

        [Tooltip("Extra drag coefficient with the air brake fully open.")]
        [SerializeField, Min(0f)] private float airBrakeDrag = 0.15f;

        [Tooltip("Seconds the air brake takes to open or close.")]
        [SerializeField, Min(0.01f)] private float airBrakeTime = 0.5f;

        [Tooltip("Sideways force coefficient per radian of sideslip, from the fuselage and the fin. Lets the rudder push the plane sideways.")]
        [SerializeField, Min(0f)] private float sideForceSlope = 0.5f;

        [Header("Engine")]
        [Tooltip("Seconds the engine takes to get most of the way (63%) to a new throttle setting.")]
        [SerializeField, Min(0.01f)] private float spoolTime = 1f;

        [Header("Fly-by-wire")]
        [Tooltip("Most g the flight computer lets the pilot pull.")]
        [SerializeField, Range(1f, 12f)] private float maxLoadFactor = 9f;

        [Tooltip("Most negative g the flight computer lets the pilot push.")]
        [SerializeField, Range(-6f, 0f)] private float minLoadFactor = -3f;

        [Tooltip("Highest angle of attack the flight computer allows. Keep it below the stall angle so the plane runs out of lift before it stalls.")]
        [SerializeField, Range(5f, 40f)] private float alphaLimit = 22f;

        [Tooltip("How fast the flight computer brings the angle of attack to what the stick asks, in 1/s.")]
        [SerializeField, Min(0.1f)] private float alphaResponse = 6f;

        [Tooltip("Fastest the nose may move against the airflow, in degrees per second.")]
        [SerializeField, Min(1f)] private float maxPitchRate = 60f;

        [Tooltip("Roll rate at full stick and full speed, in degrees per second.")]
        [SerializeField, Min(1f)] private float maxRollRate = 240f;

        [Tooltip("Airspeed (m/s) from which the plane rolls at the full rate. Slower, the ailerons bite less.")]
        [SerializeField, Min(1f)] private float fullRollSpeed = 120f;

        [Tooltip("Airspeed (m/s) from which the tail has full authority over pitch and yaw.")]
        [SerializeField, Min(1f)] private float controlSpeed = 40f;

        [Tooltip("Sideslip angle the flight computer holds with full rudder.")]
        [SerializeField, Range(0f, 20f)] private float rudderSideslip = 8f;

        [Tooltip("How fast the tail fin turns the nose into the airflow, in 1/s. Keeps the turns coordinated.")]
        [SerializeField, Min(0f)] private float sideslipResponse = 4f;

        [Tooltip("Seconds the airframe takes to reach the rotation the flight computer asks for (63% of the way).")]
        [SerializeField, Min(0.01f)] private float responseTime = 0.08f;

        [Header("On the ground")]
        [Tooltip("Pitch rate at full stick on the runway, in degrees per second: how fast the nose lifts on take-off.")]
        [SerializeField, Min(0f)] private float groundPitchRate = 12f;

        [Tooltip("Yaw rate at full rudder on the runway, in degrees per second (nose wheel steering).")]
        [SerializeField, Min(0f)] private float groundYawRate = 20f;

        public float WingArea => wingArea;
        public float LiftSlope => liftSlope;
        public float StallAngle => stallAngle;
        public float ZeroLiftDrag => zeroLiftDrag;
        public float InducedDrag => inducedDrag;
        public float DragRiseMach => dragRiseMach;
        public float WaveDrag => waveDrag;
        public float AirBrakeDrag => airBrakeDrag;
        public float AirBrakeTime => airBrakeTime;
        public float SideForceSlope => sideForceSlope;
        public float SpoolTime => spoolTime;
        public float MaxLoadFactor => maxLoadFactor;
        public float MinLoadFactor => minLoadFactor;
        public float AlphaLimit => alphaLimit;
        public float AlphaResponse => alphaResponse;
        public float MaxPitchRate => maxPitchRate;
        public float MaxRollRate => maxRollRate;
        public float FullRollSpeed => fullRollSpeed;
        public float ControlSpeed => controlSpeed;
        public float RudderSideslip => rudderSideslip;
        public float SideslipResponse => sideslipResponse;
        public float ResponseTime => responseTime;
        public float GroundPitchRate => groundPitchRate;
        public float GroundYawRate => groundYawRate;
    }
}
