using System;
using FlightSimulator.City;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Game
{
    /// <summary>
    /// Watches the landings of a plane with <see cref="LandingGear"/> and gives each one a mark when the plane stops
    /// (<see cref="LandingReport"/>). The best one is kept between matches.
    /// </summary>
    [RequireComponent(typeof(PlaneController), typeof(LandingGear), typeof(Rigidbody))]
    public class LandingJudge : MonoBehaviour, IRespawnable
    {
        public const string BestLandingKey = "FlightSimulator.BestLanding";

        /// <summary>Height of the wheels, in metres, from which it has taken off and not just bounced.</summary>
        private const float FlyingHeight = 12f;

        /// <summary>Speed, in m/s, at which it has stopped.</summary>
        private const float StoppedSpeed = 0.7f;

        private PlaneController plane;
        private LandingGear gear;
        private Rigidbody body;
        private Runway runway;

        private bool wasGrounded;
        private float sinkBefore;
        private float sink;
        private Vector3 touchdown;
        private LandingApproach approach;
        private bool stayedOnRunway;
        private bool stayedOnWheels;

        /// <summary>Raised when the plane stops after a landing.</summary>
        public event Action<LandingReport> Landed;

        /// <summary>True from the take-off to the touchdown.</summary>
        public bool IsFlying { get; private set; }

        /// <summary>True from the touchdown until the plane stops.</summary>
        public bool IsRollingOut { get; private set; }

        /// <summary>Landings of this match.</summary>
        public int Landings { get; private set; }

        /// <summary>The best mark so far on this computer, or 0.</summary>
        public int Best { get; private set; }

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            gear = GetComponent<LandingGear>();
            body = GetComponent<Rigidbody>();
            Best = PlayerPrefs.GetInt(BestLandingKey, 0);
        }

        // The city makes the runway in Awake.
        private void Start()
        {
            runway = FindAnyObjectByType<Runway>();
        }

        public void OnRespawn()
        {
            IsFlying = false;
            IsRollingOut = false;
            wasGrounded = true;
        }

        private void FixedUpdate()
        {
            if (runway == null || !plane.enabled)
            {
                return;
            }

            bool isGrounded = plane.IsGrounded;
            if (isGrounded && IsFlying)
            {
                TouchDown();
            }
            else if (isGrounded && IsRollingOut)
            {
                FollowRollOut();
            }
            else if (!isGrounded && gear.WheelsPosition.y - runway.transform.position.y > FlyingHeight)
            {
                IsFlying = true;
                IsRollingOut = false;
            }

            wasGrounded = isGrounded;

            // By the time the contact is known, the ground has already stopped the plane.
            sinkBefore = -body.linearVelocity.y;
        }

        private void TouchDown()
        {
            IsFlying = false;
            IsRollingOut = true;
            sink = sinkBefore;
            touchdown = gear.WheelsPosition;
            approach = runway.ApproachFrom(touchdown);

            // Landing past the middle is still landing on the end it came in by.
            if (Vector3.Dot(approach.Forward, body.linearVelocity) < 0f)
            {
                approach = runway.Approach(reversed: Vector3.Dot(runway.transform.forward, body.linearVelocity) < 0f);
            }

            stayedOnRunway = runway.Contains(touchdown);
            stayedOnWheels = gear.IsOnWheels;
        }

        private void FollowRollOut()
        {
            if (!wasGrounded)
            {
                // A bounce: the hardest touch counts.
                sink = Mathf.Max(sink, sinkBefore);
            }

            stayedOnRunway &= runway.Contains(transform.position);
            if (body.linearVelocity.magnitude > StoppedSpeed)
            {
                return;
            }

            IsRollingOut = false;
            Landings++;
            var report = new LandingReport(sink, approach.OffsetOf(touchdown), -approach.DistanceFrom(touchdown), stayedOnRunway, stayedOnWheels);
            if (report.Score > Best)
            {
                Best = report.Score;
                PlayerPrefs.SetInt(BestLandingKey, Best);
                PlayerPrefs.Save();
            }

            Landed?.Invoke(report);
        }
    }
}
