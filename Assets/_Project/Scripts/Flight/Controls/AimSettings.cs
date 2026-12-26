using System;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>Tuning of the easy controls (<see cref="AimControls"/>), shown in the inspector of <see cref="PlayerPlaneInput"/>.</summary>
    [Serializable]
    public class AimSettings
    {
        [Header("Pointing")]
        [Tooltip("Degrees the aim moves for each pixel of the mouse.")]
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.07f;

        [Tooltip("Farthest the aim can get from the nose, in degrees.")]
        [SerializeField, Range(5f, 80f)] private float maxAimAngle = 30f;

        [Tooltip("Steepest climb or dive that can be pointed at, in degrees.")]
        [SerializeField, Range(10f, 85f)] private float maxClimbAngle = 65f;

        [Tooltip("Climb or dive with the stick fully up or down, in degrees.")]
        [SerializeField, Range(10f, 85f)] private float stickClimbAngle = 50f;

        [Tooltip("How far to the side the stick points when fully pushed, in degrees. The plane keeps turning after it.")]
        [SerializeField, Range(1f, 60f)] private float stickTurnAngle = 14f;

        [Tooltip("How fast the stick gets there, in full pushes per second, so that a key is not a jerk.")]
        [SerializeField, Min(0.1f)] private float stickRate = 4f;

        [Header("Flying there")]
        [Tooltip("Turn rate asked for each degree off the aim, in degrees per second.")]
        [SerializeField, Min(0.1f)] private float turnGain = 2f;

        [Tooltip("Hardest turn, in g.")]
        [SerializeField, Range(1f, 9f)] private float maxTurnLoad = 7f;

        [Tooltip("Hardest push of the nose down, in g.")]
        [SerializeField, Range(-3f, 0.5f)] private float minLoad = -2.5f;

        [Tooltip("Roll rate asked for each degree off the wanted bank, in degrees per second.")]
        [SerializeField, Min(0.1f)] private float rollGain = 5f;

        [Tooltip("Speed the plane holds on its own, in m/s.")]
        [SerializeField, Min(0f)] private float cruiseSpeed = 160f;

        [Tooltip("Speed it holds with the faster button (R2 or Shift), in m/s.")]
        [SerializeField, Min(0f)] private float fastSpeed = 230f;

        [Tooltip("Speed it holds with the slower button (L2 or Ctrl), in m/s.")]
        [SerializeField, Min(0f)] private float slowSpeed = 100f;

        [Header("Not crashing")]
        [Tooltip("Height it does not go under, in metres.")]
        [SerializeField, Min(0f)] private float minimumHeight = 35f;

        [Tooltip("Seconds of flight ahead it looks for buildings.")]
        [SerializeField, Min(0.5f)] private float lookAheadTime = 2.8f;

        [Tooltip("Room it leaves to a building, in metres.")]
        [SerializeField, Min(1f)] private float clearance = 14f;

        [Header("Help with the weapons")]
        [Tooltip("Farthest target the aim is helped with, in metres.")]
        [SerializeField, Min(0f)] private float helpRange = 900f;

        [Tooltip("The help starts with the aim this close to where to shoot, in degrees.")]
        [SerializeField, Range(0f, 30f)] private float helpAngle = 7f;

        [Tooltip("How much of the way to the shot the help covers: 0 none, 1 all.")]
        [SerializeField, Range(0f, 1f)] private float helpStrength = 0.8f;

        [Tooltip("The flares go off on their own with a missile this close, in metres. 0 leaves them to the player.")]
        [SerializeField, Min(0f)] private float flareDistance = 700f;

        public float MouseSensitivity => mouseSensitivity;
        public float MaxAimAngle => maxAimAngle;
        public float MaxClimbAngle => maxClimbAngle;
        public float StickClimbAngle => stickClimbAngle;
        public float StickTurnAngle => stickTurnAngle;
        public float StickRate => stickRate;
        public float TurnGain => turnGain;
        public float MaxTurnLoad => maxTurnLoad;
        public float MinLoad => minLoad;
        public float RollGain => rollGain;
        public float CruiseSpeed => cruiseSpeed;
        public float FastSpeed => fastSpeed;
        public float SlowSpeed => slowSpeed;
        public float MinimumHeight => minimumHeight;
        public float LookAheadTime => lookAheadTime;
        public float Clearance => clearance;
        public float HelpRange => helpRange;
        public float HelpAngle => helpAngle;
        public float HelpStrength => helpStrength;
        public float FlareDistance => flareDistance;
    }
}
