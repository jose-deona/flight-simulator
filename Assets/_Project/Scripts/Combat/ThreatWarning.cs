using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Radar warning of a plane: whether anyone is locking on to it and how many missiles are
    /// chasing it. The HUD shows it to the player, and the AI (Phase 4) can read the same values.
    ///
    /// It looks every frame instead of waiting to be told: it goes through the active
    /// <see cref="TargetLock"/>s and the missiles in flight and checks whether this plane is their
    /// target. So when a missile switches to a flare, the warning updates on its own.
    /// Everyone can target everyone, so the warning does not care who is aiming.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class ThreatWarning : MonoBehaviour
    {
        private Health health;

        /// <summary>True while some plane is locking on (lock not finished yet) or has locked on to this one.</summary>
        public bool IsBeingLocked { get; private set; }

        /// <summary>True while some plane has a finished lock on this one.</summary>
        public bool IsLocked { get; private set; }

        /// <summary>Missiles currently chasing this plane.</summary>
        public int IncomingMissiles { get; private set; }

        /// <summary>Distance (m) to the closest missile chasing this plane, or infinity if there is none.</summary>
        public float ClosestMissileDistance { get; private set; } = float.PositiveInfinity;

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        private void Update()
        {
            UpdateLocks();
            UpdateMissiles();
        }

        private void UpdateLocks()
        {
            bool beingLocked = false;
            bool locked = false;
            foreach (TargetLock other in TargetLock.Active)
            {
                if (other == null || other.Candidate != health)
                {
                    continue;
                }

                beingLocked = true;
                locked |= other.IsLocked;
            }

            IsBeingLocked = beingLocked;
            IsLocked = locked;
        }

        private void UpdateMissiles()
        {
            int count = 0;
            float closest = float.PositiveInfinity;
            foreach (Missile missile in Missile.InFlight)
            {
                // A missile's target is the plane's root transform (TargetLock.CurrentTarget).
                if (missile == null || missile.Target != transform)
                {
                    continue;
                }

                count++;
                closest = Mathf.Min(closest, Vector3.Distance(missile.transform.position, transform.position));
            }

            IncomingMissiles = count;
            ClosestMissileDistance = closest;
        }
    }
}
