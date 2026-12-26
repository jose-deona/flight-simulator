using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// The plane of another player, as seen on this computer. It is a plane like the others, with its
    /// model, sound, flame and explosion, but flown by a <see cref="RemoteFlightModel"/> with what
    /// arrives from the network. It does not decide anything: it crashes when its pilot has crashed.
    /// It has no collisions yet, because each computer would see them at a slightly different moment.
    /// </summary>
    [RequireComponent(typeof(PlaneController), typeof(PlaneCrash), typeof(Rigidbody))]
    public class RemotePlane : MonoBehaviour
    {
        /// <summary>A plane rolls faster than the 7 rad/s Unity allows a body by default.</summary>
        private const float FastestSpin = 50f;

        private readonly RemoteMotion motion = new RemoteMotion();
        private PlaneController plane;
        private PlaneCrash crash;
        private Rigidbody body;
        private RemoteFlightModel flight;

        /// <summary>Speed of the plane, in m/s.</summary>
        public Vector3 Velocity => body.linearVelocity;

        public bool HasCrashed => crash.HasCrashed;

        /// <summary>Hands the plane over to the network. Call it right after creating the plane.</summary>
        public void TakeOver()
        {
            plane = GetComponent<PlaneController>();
            crash = GetComponent<PlaneCrash>();
            body = GetComponent<Rigidbody>();

            flight = new RemoteFlightModel(body, motion, plane.StallSpeed);
            plane.FlyWith(flight);
            body.useGravity = false;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            body.maxAngularVelocity = FastestSpin;
            body.detectCollisions = false;

            // Only its pilot's computer knows whether it has been hit.
            if (TryGetComponent(out Health health))
            {
                health.IsInvulnerable = true;
            }
        }

        /// <summary>Takes a state that has just arrived from the plane's pilot.</summary>
        public void Receive(in PlaneState state)
        {
            if (!motion.Receive(state, OnlineClock.PhysicsTime, out bool jumped))
            {
                return;
            }

            PlaneInput input = plane.Input;
            input.Throttle = state.Throttle;
            input.Pitch = state.Pitch;
            input.Roll = state.Roll;
            input.Yaw = state.Yaw;

            if (crash.HasCrashed && !state.Crashed)
            {
                PutTogether();
                jumped = true;
            }

            if (jumped)
            {
                flight.Place();
            }

            if (state.Crashed && !crash.HasCrashed)
            {
                flight.Place();
                crash.Crash();
            }
        }

        /// <summary>Its pilot has respawned: every part of the plane goes back to new, as in a normal respawn.</summary>
        private void PutTogether()
        {
            foreach (IRespawnable part in GetComponents<IRespawnable>())
            {
                part.OnRespawn();
            }
        }
    }
}
