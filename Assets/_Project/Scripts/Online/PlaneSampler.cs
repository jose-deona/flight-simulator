using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Reads the plane flown on this computer to send it to the other players. It looks at it every
    /// physics step, not only when it is sent, because the acceleration comes from how the speed
    /// changes from one step to the next.
    /// </summary>
    public sealed class PlaneSampler
    {
        /// <summary>Seconds the acceleration is averaged over, so a shake does not send the plane off course.</summary>
        private const float AccelerationTime = 0.05f;

        private readonly PlaneController plane;
        private readonly PlaneCrash crash;
        private readonly Rigidbody body;
        private readonly Health health;
        private readonly MachineGun gun;

        private Vector3 lastVelocity;
        private Vector3 acceleration;
        private bool hasVelocity;
        private bool hasFired;

        public PlaneSampler(PlaneController plane)
        {
            this.plane = plane;
            crash = plane.GetComponent<PlaneCrash>();
            body = plane.GetComponent<Rigidbody>();
            health = plane.GetComponent<Health>();
            gun = plane.GetComponent<MachineGun>();
        }

        /// <summary>Goes up by one on every respawn. See <see cref="PlaneState.Life"/>.</summary>
        public byte Life { get; private set; }

        /// <summary>The plane is back at its start: the next state is the first one of a new life.</summary>
        public void OnRespawned()
        {
            Life++;
            hasVelocity = false;
            acceleration = Vector3.zero;
        }

        /// <summary>Follows the speed of the plane. Call it every physics step.</summary>
        public void Step(float deltaTime)
        {
            Vector3 velocity = body.linearVelocity;
            if (crash.HasCrashed || !hasVelocity)
            {
                acceleration = Vector3.zero;
                hasVelocity = !crash.HasCrashed;
            }
            else
            {
                Vector3 measured = (velocity - lastVelocity) / deltaTime;
                acceleration = Vector3.Lerp(acceleration, measured, 1f - Mathf.Exp(-deltaTime / AccelerationTime));
            }

            lastVelocity = velocity;

            // Kept until it is sent, so a quick pull of the trigger is not lost between two states.
            hasFired |= gun.IsFiring;
        }

        /// <summary>The plane as it is in this physics step, to be sent.</summary>
        public PlaneState Read()
        {
            bool firing = hasFired;
            hasFired = false;
            return new PlaneState
            {
                Time = OnlineClock.PhysicsTime,
                Position = body.position,
                Rotation = body.rotation,
                Velocity = body.linearVelocity,
                Acceleration = acceleration,
                AngularVelocity = body.angularVelocity,
                Throttle = plane.Input.Throttle,
                Pitch = plane.Input.Pitch,
                Roll = plane.Input.Roll,
                Yaw = plane.Input.Yaw,
                AirBrake = plane.Input.AirBrake,
                Health = crash.HasCrashed ? 0f : health.Fraction,
                Crashed = crash.HasCrashed,
                Firing = firing,
                Protected = health.IsInvulnerable,
                Life = Life,
            };
        }
    }
}
