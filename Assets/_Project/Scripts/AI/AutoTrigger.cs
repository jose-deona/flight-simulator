using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.AI
{
    /// <summary>
    /// Simple scripted trigger for armed drones, until the ML-Agents pilot (Phase 4) takes over:
    /// fires a missile when its <see cref="TargetLock"/> has a lock, at most every few seconds,
    /// and fires the gun while the target is close and right in front of the nose.
    /// Like every pilot, it only presses the buttons in <see cref="PlaneInput"/>; the
    /// launcher and the gun do the rest.
    /// </summary>
    [RequireComponent(typeof(PlaneController), typeof(TargetLock))]
    public class AutoTrigger : MonoBehaviour
    {
        [Tooltip("Minimum seconds between two missiles.")]
        [SerializeField, Min(0f)] private float missileInterval = 8f;

        [Tooltip("The gun fires while the target is closer than this, in metres.")]
        [SerializeField, Min(0f)] private float gunRange = 600f;

        [Tooltip("...and within this angle (degrees) of the nose.")]
        [SerializeField, Range(0f, 30f)] private float gunAngle = 4f;

        private PlaneController plane;
        private TargetLock targetLock;
        private float nextMissileTime;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            targetLock = GetComponent<TargetLock>();
        }

        private void Start()
        {
            // Give the player a moment at the start of the scene.
            nextMissileTime = Time.time + missileInterval;
        }

        private void Update()
        {
            PlaneInput input = plane.Input;

            // The launcher fires on the press, so the button is held for a single frame.
            bool fireMissile = targetLock.IsLocked && Time.time >= nextMissileTime;
            input.FireMissile = fireMissile;
            if (fireMissile)
            {
                nextMissileTime = Time.time + missileInterval;
            }

            input.FireGun = TargetInGunSights();
        }

        private bool TargetInGunSights()
        {
            Health target = targetLock.Candidate;
            if (target == null)
            {
                return false;
            }

            Vector3 toTarget = target.transform.position - transform.position;
            return toTarget.sqrMagnitude <= gunRange * gunRange
                && Vector3.Angle(transform.forward, toTarget) <= gunAngle;
        }
    }
}
