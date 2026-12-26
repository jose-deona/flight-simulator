using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// The plane of another player, as seen on this computer. It is a plane like the others, with its
    /// model, weapons, sound, flame and explosion, but flown by a <see cref="RemoteFlightModel"/> with what
    /// arrives from the network. It does not decide anything: it crashes when its pilot has crashed, its
    /// rounds do no damage, and it can be hit, but only its pilot's computer takes the health away
    /// (<see cref="OnlineDamage"/>). It collides with nothing, because each computer would see it at a
    /// slightly different moment.
    /// </summary>
    [RequireComponent(typeof(PlaneController), typeof(PlaneCrash), typeof(Rigidbody))]
    [RequireComponent(typeof(Health), typeof(MachineGun), typeof(PlaneRespawn))]
    public class RemotePlane : MonoBehaviour
    {
        /// <summary>A plane rolls faster than the 7 rad/s Unity allows a body by default.</summary>
        private const float FastestSpin = 50f;

        /// <summary>Seconds without news after which its gun stops: its pilot may have lost the connection.</summary>
        private const double LongestSilence = 0.5d;

        private readonly RemoteMotion motion = new RemoteMotion();
        private PlaneController plane;
        private PlaneCrash crash;
        private Rigidbody body;
        private Health health;
        private RemoteFlightModel flight;

        /// <summary>Speed of the plane, in m/s.</summary>
        public Vector3 Velocity => body.linearVelocity;

        public bool HasCrashed => crash.HasCrashed;

        /// <summary>Which life its pilot is on. See <see cref="PlaneState.Life"/>.</summary>
        public byte Life => motion.Last.Life;

        /// <summary>Hands the plane over to the network. Call it right after creating the plane.</summary>
        public void TakeOver()
        {
            plane = GetComponent<PlaneController>();
            crash = GetComponent<PlaneCrash>();
            body = GetComponent<Rigidbody>();
            health = GetComponent<Health>();

            flight = new RemoteFlightModel(body, motion, plane.StallSpeed);
            plane.FlyWith(flight);
            body.useGravity = false;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            body.maxAngularVelocity = FastestSpin;

            // Bullets and missiles look for planes with rays, which still find it.
            body.excludeLayers = ~0;

            GetComponent<MachineGun>().IsHarmless = true;
            crash.IsWreckHarmless = true;

            // Its pilot also says when it cannot be hurt, so this does not have to count it here.
            GetComponent<PlaneRespawn>().enabled = false;
        }

        private void FixedUpdate()
        {
            if (OnlineClock.PhysicsTime - motion.Last.Time > LongestSilence)
            {
                plane.Input.FireGun = false;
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
            input.AirBrake = state.AirBrake;
            input.FireGun = state.Firing;

            if (crash.HasCrashed && !state.Crashed)
            {
                PutTogether();
                jumped = true;
            }

            health.Show(state.Health);
            health.IsInvulnerable = state.Protected;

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
