using Unity.Netcode;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Everything the other players need to draw a plane, at one moment of the <see cref="OnlineClock"/>:
    /// where it is, how it moves, so they can work out where it goes next, and what its pilot is
    /// doing, for the flame, the control surfaces and the sound.
    /// </summary>
    public struct PlaneState : INetworkSerializable
    {
        /// <summary>When the plane was like this, in the time shared by all players (s).</summary>
        public double Time;

        public Vector3 Position;
        public Quaternion Rotation;

        /// <summary>Velocity (m/s), acceleration (m/s²) and turn rate (rad/s), all in world axes.</summary>
        public Vector3 Velocity;
        public Vector3 Acceleration;
        public Vector3 AngularVelocity;

        public float Throttle;
        public float Pitch;
        public float Roll;
        public float Yaw;

        public bool Crashed;

        /// <summary>
        /// Goes up by one on every respawn (and wraps round), so the jump back to the start is not
        /// drawn as a flight across the map, even when some states are lost on the way.
        /// </summary>
        public byte Life;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Time);
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Rotation);
            serializer.SerializeValue(ref Velocity);
            serializer.SerializeValue(ref Acceleration);
            serializer.SerializeValue(ref AngularVelocity);
            SerializeControl(serializer, ref Throttle);
            SerializeControl(serializer, ref Pitch);
            SerializeControl(serializer, ref Roll);
            SerializeControl(serializer, ref Yaw);
            serializer.SerializeValue(ref Crashed);
            serializer.SerializeValue(ref Life);
        }

        /// <summary>A control goes from -1 to 1 and is only used to draw, so one byte is plenty.</summary>
        private static void SerializeControl<T>(BufferSerializer<T> serializer, ref float control) where T : IReaderWriter
        {
            sbyte step = (sbyte)Mathf.RoundToInt(Mathf.Clamp(control, -1f, 1f) * sbyte.MaxValue);
            serializer.SerializeValue(ref step);
            control = step / (float)sbyte.MaxValue;
        }
    }
}
