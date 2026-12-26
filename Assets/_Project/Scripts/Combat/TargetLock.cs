using System;
using System.Collections.Generic;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Locks on to enemy planes in front of the nose. The plane closest to the centre of a
    /// cone ahead becomes the candidate; keeping it in the cone for <see cref="lockTime"/>
    /// locks it. The lock is lost when the target dies, gets too far or leaves a wider cone.
    ///
    /// Planes on the same <see cref="Team"/> are never locked.
    ///
    /// Weapons get the target through <see cref="ITargetProvider"/>, so they do not depend on
    /// how it was chosen, and the HUD reads the candidate and the lock progress.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class TargetLock : MonoBehaviour, ITargetProvider
    {
        [Tooltip("Farthest distance (m) at which a plane can be locked.")]
        [SerializeField, Min(1f)] private float maxRange = 1500f;

        [Tooltip("Half-angle (degrees) of the cone ahead of the nose where a lock can start.")]
        [SerializeField, Range(1f, 60f)] private float lockAngle = 15f;

        [Tooltip("Half-angle (degrees) the target may move out to once locked before the lock is lost.")]
        [SerializeField, Range(1f, 90f)] private float keepAngle = 25f;

        [Tooltip("Seconds the candidate has to stay in the cone to be locked.")]
        [SerializeField, Min(0f)] private float lockTime = 0.8f;

        private PlaneController plane;
        private Health ownHealth;

        private static readonly List<TargetLock> active = new List<TargetLock>();

        /// <summary>Every enabled TargetLock, so a plane's ThreatWarning can see who is aiming at it.</summary>
        public static IReadOnlyList<TargetLock> Active => active;

        /// <summary>Raised when a target gets locked.</summary>
        public event Action<Health> Locked;

        /// <summary>Raised when the locked target is lost (destroyed, too far or out of view).</summary>
        public event Action<Health> LockLost;

        /// <summary>Plane being locked or already locked, or null.</summary>
        public Health Candidate { get; private set; }

        /// <summary>From 0 to 1 while locking the candidate; 1 once it is locked.</summary>
        public float LockProgress { get; private set; }

        public bool IsLocked { get; private set; }

        /// <summary>Planes that must never be locked, such as wingmen; null to lock any plane.</summary>
        public Predicate<Health> Ignore { get; set; }

        /// <summary>The locked plane, or null. This is what the missiles home in on.</summary>
        public Transform CurrentTarget => IsLocked && Candidate != null ? Candidate.transform : null;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            ownHealth = GetComponent<Health>();
        }

        private void OnEnable()
        {
            active.Add(this);
        }

        private void OnDisable()
        {
            active.Remove(this);
            Release();
        }

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            active.Clear();
        }

        private void OnValidate()
        {
            keepAngle = Mathf.Max(keepAngle, lockAngle);
        }

        private void Update()
        {
            // A crashed plane (flight model off) locks nothing.
            if (!plane.enabled)
            {
                Release();
                return;
            }

            if (IsLocked)
            {
                if (!IsValid(Candidate, keepAngle))
                {
                    Release();
                }

                return;
            }

            Health best = FindBestTarget();
            if (best != Candidate)
            {
                // A new plane in the cone starts the lock again from zero.
                Candidate = best;
                LockProgress = 0f;
            }

            if (Candidate == null)
            {
                return;
            }

            LockProgress = lockTime > 0f ? Mathf.Min(1f, LockProgress + Time.deltaTime / lockTime) : 1f;
            if (LockProgress >= 1f)
            {
                IsLocked = true;
                Locked?.Invoke(Candidate);
            }
        }

        /// <summary>The living plane inside the lock cone closest to the centre of view.</summary>
        private Health FindBestTarget()
        {
            Health best = null;
            float bestAngle = float.MaxValue;
            foreach (Health target in Health.Active)
            {
                if (!IsValid(target, lockAngle))
                {
                    continue;
                }

                float angle = AngleFromNose(target);
                if (angle < bestAngle)
                {
                    best = target;
                    bestAngle = angle;
                }
            }

            return best;
        }

        private bool IsValid(Health target, float maxAngle)
        {
            if (target == null || target == ownHealth || target.IsDead || !target.isActiveAndEnabled
                || Team.AreAllies(ownHealth, target) || (Ignore != null && Ignore(target)))
            {
                return false;
            }

            Vector3 toTarget = target.transform.position - transform.position;
            return toTarget.sqrMagnitude <= maxRange * maxRange && AngleFromNose(target) <= maxAngle;
        }

        private float AngleFromNose(Health target)
        {
            return Vector3.Angle(transform.forward, target.transform.position - transform.position);
        }

        private void Release()
        {
            bool wasLocked = IsLocked;
            Health lost = Candidate;

            IsLocked = false;
            Candidate = null;
            LockProgress = 0f;

            if (wasLocked)
            {
                LockLost?.Invoke(lost);
            }
        }
    }
}
