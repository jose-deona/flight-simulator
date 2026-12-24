using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Flies a plane that another player is flying on their computer: instead of lift and thrust, it
    /// gives the body the speed and the spin that take it where <see cref="RemoteMotion"/> says it is.
    /// The plane really moves at that speed, so its sound, its flame and its vapour trails work as on any
    /// other plane without knowing that it comes from the network.
    /// </summary>
    public sealed class RemoteFlightModel : IFlightModel
    {
        private readonly Rigidbody body;
        private readonly RemoteMotion motion;

        /// <param name="stallSpeed">Stall speed of the plane being copied, in m/s, for whoever asks.</param>
        public RemoteFlightModel(Rigidbody body, RemoteMotion motion, float stallSpeed)
        {
            this.body = body;
            this.motion = motion;
            StallSpeed = stallSpeed;
        }

        public float StallSpeed { get; }

        /// <summary>Whoever flies it already feels the stall, and what arrives has it in.</summary>
        public bool IsStalled => false;

        public void Fly(float deltaTime)
        {
            if (!motion.HasState)
            {
                return;
            }

            // The step goes from now to one deltaTime later: that is where the plane has to end up.
            motion.Correct(deltaTime);
            motion.At(OnlineClock.PhysicsTime + deltaTime, out Vector3 position, out Quaternion rotation);
            body.linearVelocity = (position - body.position) / deltaTime;
            body.angularVelocity = Spin(body.rotation, rotation) / deltaTime;
        }

        public void Reset()
        {
        }

        /// <summary>Puts the plane straight where it is now, without flying there.</summary>
        public void Place()
        {
            motion.At(OnlineClock.PhysicsTime, out Vector3 position, out Quaternion rotation);
            body.transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
        }

        /// <summary>The shortest turn between two rotations, as an axis as long as the angle (rad).</summary>
        private static Vector3 Spin(Quaternion from, Quaternion to)
        {
            (to * Quaternion.Inverse(from)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
            {
                angle -= 360f;
            }

            return float.IsInfinity(axis.x) ? Vector3.zero : axis * (angle * Mathf.Deg2Rad);
        }
    }
}
