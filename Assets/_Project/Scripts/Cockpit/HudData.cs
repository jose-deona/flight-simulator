using UnityEngine;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// Everything the head-up display shows in one frame, gathered from the plane by
    /// <see cref="HeadUpDisplay"/> and drawn by <see cref="HudSymbology"/>.
    /// </summary>
    public struct HudData
    {
        /// <summary>The plane's rotation in the world.</summary>
        public Quaternion Attitude;

        /// <summary>The plane's velocity in the world, in m/s.</summary>
        public Vector3 Velocity;

        public float SpeedKmh;
        public float Altitude;

        /// <summary>Compass heading of the nose, 0 to 360 degrees.</summary>
        public float Heading;

        public float AngleOfAttack;

        /// <summary>The g the pilot feels: 1 in level flight.</summary>
        public float LoadFactor;

        public float Mach;

        /// <summary>Throttle, 0 to 1.</summary>
        public float Throttle;

        public bool Stalled;

        public bool HasMissiles;
        public int Missiles;

        public bool HasFlares;
        public int Flares;

        public bool HasGun;

        /// <summary>Gun heat, 0 to 1.</summary>
        public float GunHeat;
        public bool GunOverheated;

        /// <summary>Someone is locking on to the plane.</summary>
        public bool BeingLocked;

        /// <summary>Someone has locked on to the plane.</summary>
        public bool LockedOnto;

        public bool MissileIncoming;

        /// <summary>The target lock has a plane in its sights.</summary>
        public bool HasTarget;

        /// <summary>Direction to the target, in the plane's axes (x right, y up, z forward).</summary>
        public Vector3 TargetDirection;

        /// <summary>Distance to the target, in metres.</summary>
        public float TargetDistance;

        /// <summary>How far the lock is, 0 to 1.</summary>
        public float LockProgress;

        public bool TargetLocked;
    }
}
