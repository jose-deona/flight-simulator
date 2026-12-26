using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Commands a pilot sends to a plane in a single frame.
    /// Filled by the player (controller) or by the AI agent, and read by the PlaneController,
    /// so both kinds of pilot drive exactly the same flight model.
    /// </summary>
    [System.Serializable]
    public class PlaneInput
    {
        [SerializeField, Range(-1f, 1f)] private float pitch;
        [SerializeField, Range(-1f, 1f)] private float roll;
        [SerializeField, Range(-1f, 1f)] private float yaw;
        [SerializeField, Range(0f, 1f)] private float throttle;
        [SerializeField, Range(0f, 1f)] private float airBrake;
        [SerializeField] private bool fireGun;
        [SerializeField] private bool fireMissile;
        [SerializeField] private bool dropFlares;

        /// <summary>Nose up (+1) or down (-1).</summary>
        public float Pitch
        {
            get => pitch;
            set => pitch = Mathf.Clamp(value, -1f, 1f);
        }

        /// <summary>Bank right (+1) or left (-1).</summary>
        public float Roll
        {
            get => roll;
            set => roll = Mathf.Clamp(value, -1f, 1f);
        }

        /// <summary>Rudder right (+1) or left (-1).</summary>
        public float Yaw
        {
            get => yaw;
            set => yaw = Mathf.Clamp(value, -1f, 1f);
        }

        /// <summary>Engine power, from idle (0) to full (1).</summary>
        public float Throttle
        {
            get => throttle;
            set => throttle = Mathf.Clamp01(value);
        }

        /// <summary>Air brake, from closed (0) to fully open (1).</summary>
        public float AirBrake
        {
            get => airBrake;
            set => airBrake = Mathf.Clamp01(value);
        }

        public bool FireGun
        {
            get => fireGun;
            set => fireGun = value;
        }

        public bool FireMissile
        {
            get => fireMissile;
            set => fireMissile = value;
        }

        /// <summary>Drops a salvo of flares on the press, like the missile trigger.</summary>
        public bool DropFlares
        {
            get => dropFlares;
            set => dropFlares = value;
        }

        /// <summary>Releases every control except the throttle, which keeps its last value.</summary>
        public void ReleaseControls()
        {
            pitch = 0f;
            roll = 0f;
            yaw = 0f;
            airBrake = 0f;
            fireGun = false;
            fireMissile = false;
            dropFlares = false;
        }
    }
}
