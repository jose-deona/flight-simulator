using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// One moving surface of a plane (an aileron, an elevator, a rudder, the air brake), turned around its hinge
    /// by one of the pilot's commands. The surface's mesh hangs from the hinge object, so turning
    /// the hinge swings the trailing edge up and down or left and right.
    /// </summary>
    [System.Serializable]
    public class ControlSurface
    {
        /// <summary>The pilot command a surface follows.</summary>
        public enum Command
        {
            Pitch,
            Roll,
            Yaw,
            AirBrake
        }

        [Tooltip("Object placed on the hinge line; the surface's mesh is its child.")]
        [SerializeField] private Transform hinge;

        [SerializeField] private Command command;

        [Tooltip("Local axis of the hinge: X (1, 0, 0) for ailerons, elevators and the air brake, Y (0, 1, 0) for a rudder.")]
        [SerializeField] private Vector3 hingeAxis = Vector3.right;

        [Tooltip("Degrees the surface turns at full command. A negative value turns it the other way, as on the left aileron.")]
        [SerializeField, Range(-45f, 45f)] private float maxDeflection = 20f;

        private Quaternion neutral = Quaternion.identity;

        /// <summary>Current deflection in degrees, positive raising the trailing edge (or moving it left on a rudder).</summary>
        public float Angle { get; private set; }

        /// <summary>Remembers the hinge's resting rotation, so the surface turns from there.</summary>
        public void Initialize()
        {
            if (hinge != null)
            {
                neutral = hinge.localRotation;
            }
        }

        /// <summary>
        /// Moves the surface towards the angle the command asks for, by at most
        /// <paramref name="maxStep"/> degrees, the way a real actuator cannot jump.
        /// </summary>
        public void Follow(PlaneInput input, float maxStep)
        {
            float target = CommandValue(input) * maxDeflection;
            Angle = Mathf.MoveTowards(Angle, target, maxStep);
            Apply();
        }

        /// <summary>Puts the surface back in line with the wing or the tail.</summary>
        public void Center()
        {
            Angle = 0f;
            Apply();
        }

        private float CommandValue(PlaneInput input)
        {
            switch (command)
            {
                case Command.Pitch:
                    return input.Pitch;
                case Command.Roll:
                    return input.Roll;
                case Command.AirBrake:
                    return input.AirBrake;
                default:
                    return input.Yaw;
            }
        }

        private void Apply()
        {
            if (hinge != null)
            {
                hinge.localRotation = neutral * Quaternion.AngleAxis(Angle, hingeAxis);
            }
        }
    }
}
