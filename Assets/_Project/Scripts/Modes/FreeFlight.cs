using FlightSimulator.City;
using FlightSimulator.Combat;
using FlightSimulator.Flight;
using FlightSimulator.Game;
using UnityEngine;

namespace FlightSimulator.Modes
{
    /// <summary>
    /// The player's plane in a free flight: no weapons, wheels, as many lives as it takes and a runway to start from and
    /// come back to. <see cref="MatchSetup"/> adds it. While the plane flies it shows the way down to the closest end
    /// of the runway.
    /// </summary>
    public class FreeFlight : MonoBehaviour
    {
        /// <summary>Height, in metres, from which the way down is shown, so that it is not in front during the take-off.</summary>
        private const float WayDownHeight = 40f;

        /// <summary>Seconds that the plane stays on its belly before it goes back to the start.</summary>
        private const float BellyTime = 6f;

        private PlaneController plane;
        private Rigidbody body;
        private PlaneRespawn respawn;
        private Runway runway;
        private float respawnTime = -1f;

        public LandingGear Gear { get; private set; }

        public LandingJudge Judge { get; private set; }

        /// <summary>The way down to the closest end of the runway.</summary>
        public LandingApproach WayDown { get; private set; }

        /// <summary>True while the plane is on that way down.</summary>
        public bool IsComingIn { get; private set; }

        /// <summary>Gets the plane ready, before it wakes up.</summary>
        public void Prepare(Transform cityCentre)
        {
            SwitchOff<MachineGun>();
            SwitchOff<TargetLock>();
            SwitchOff<MissileLauncher>();
            SwitchOff<FlareDispenser>();
            SwitchOff<ThreatWarning>();

            // The wheels hang from the plane before its flight model looks for the point it sits on.
            Gear = gameObject.AddComponent<LandingGear>();
            Judge = gameObject.AddComponent<LandingJudge>();
            GetComponent<PlayerLives>().IsUnlimited = true;
            GetComponent<AirStart>().StartStopped();

            Pose start = Runway.StartNextTo(cityCentre);
            Vector3 position = start.position + Vector3.up * (LandingGear.Height + 0.02f);
            transform.SetPositionAndRotation(position, start.rotation);

            // The body has to move too, or it would take the plane back.
            body = GetComponent<Rigidbody>();
            body.position = position;
            body.rotation = start.rotation;
        }

        private void Start()
        {
            plane = GetComponent<PlaneController>();
            respawn = GetComponent<PlaneRespawn>();
            runway = FindAnyObjectByType<Runway>();
            if (runway == null)
            {
                Debug.LogError($"{name}: a free flight needs a city with a runway.", this);
                enabled = false;
                return;
            }

            Gear.Runway = runway;
            GetComponent<PlayerPlaneInput>().Runway = runway;
            Judge.Landed += OnLanded;
            WayDown = runway.ApproachFrom(transform.position);
        }

        private void OnDestroy()
        {
            if (Judge != null)
            {
                Judge.Landed -= OnLanded;
            }
        }

        private void Update()
        {
            Vector3 position = transform.position;
            WayDown = runway.ApproachFrom(position);
            bool isFlying = plane.enabled && !plane.IsGrounded;
            IsComingIn = isFlying && WayDown.IsComingIn(position, body.linearVelocity);
            bool isReversed = Vector3.Dot(WayDown.Forward, runway.transform.forward) < 0f;
            runway.ShowWayDown(isFlying && (IsComingIn || position.y > WayDownHeight), isReversed);

            if (respawnTime >= 0f && Time.time >= respawnTime)
            {
                respawnTime = -1f;
                respawn.Respawn();
            }
        }

        /// <summary>A landing leaves the plane as new. On its belly it cannot go anywhere, so it goes back to the start.</summary>
        private void OnLanded(LandingReport report)
        {
            if (TryGetComponent(out Health health))
            {
                health.Show(1f);
            }

            if (!report.IsOnWheels)
            {
                respawnTime = Time.time + BellyTime;
            }
        }

        private void SwitchOff<T>() where T : Behaviour
        {
            if (TryGetComponent(out T part))
            {
                part.enabled = false;
            }
        }
    }
}
