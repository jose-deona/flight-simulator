using System;
using System.Collections;
using FlightSimulator.City;
using FlightSimulator.Combat;
using FlightSimulator.Flight;
using FlightSimulator.Game;
using FlightSimulator.Modes;
using FlightSimulator.Settings;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FlightSimulator.Tests
{
    /// <summary>A whole free flight in the real city: taking off, landing and crashing.</summary>
    public class FreeFlightTests : PlayModeTest
    {
        private PlaneController plane;
        private Rigidbody body;
        private FreeFlight flight;
        private Runway runway;
        private LandingReport? landing;

        [UnityTest]
        public IEnumerator StartsStoppedOnTheRunwayWithNobodyElse()
        {
            yield return Begin();
            yield return Seconds(3f);

            MatchManager match = Object.FindAnyObjectByType<MatchManager>();
            Assert.That(match.EnemyCount, Is.EqualTo(0));
            Assert.That(match.IsDecided, Is.False);
            Assert.That(Health.Active.Count, Is.EqualTo(1), "only the player");
            Assert.That(plane.GetComponent<MachineGun>().isActiveAndEnabled, Is.False);
            Assert.That(runway.Contains(plane.transform.position), Is.True);
            Assert.That(plane.IsGrounded, Is.True);
            Assert.That(flight.Gear.IsOnWheels, Is.True);
            Assert.That(body.linearVelocity.magnitude, Is.LessThan(0.05f));
            Assert.That(plane.Altitude, Is.EqualTo(LandingGear.Height).Within(0.1f), "it stands on its wheels");
            Assert.That(plane.Pitch, Is.EqualTo(0f).Within(1f));
        }

        [UnityTest]
        public IEnumerator TakesOffFromTheRunway()
        {
            yield return Begin();
            TakeTheControls();
            plane.Input.Throttle = 1f;
            yield return Until(() => plane.ForwardSpeed > 60f, 15f);
            Assert.That(plane.IsGrounded, Is.True);
            Assert.That(runway.Contains(plane.transform.position), Is.True);

            plane.Input.Pitch = 0.6f;
            yield return Until(() => !plane.IsGrounded, 5f);
            Assert.That(runway.Contains(plane.transform.position), Is.True, "before the end of the runway");

            plane.Input.Pitch = 0.1f;
            yield return Until(() => plane.Altitude > 60f, 15f);
            Assert.That(plane.Altitude, Is.GreaterThan(60f));
            Assert.That(flight.Judge.IsFlying, Is.True);

            plane.Input.Pitch = 0f;
            plane.Input.DropFlares = true;
            yield return Seconds(3f);
            Assert.That(flight.Gear.Extension, Is.EqualTo(0f), "the wheels go up");
        }

        [UnityTest]
        public IEnumerator TheBrakesStopThePlane()
        {
            yield return Begin();
            TakeTheControls();
            body.linearVelocity = plane.transform.forward * 60f;
            plane.Input.AirBrake = 1f;
            Vector3 from = plane.transform.position;
            yield return Until(() => body.linearVelocity.magnitude < 0.5f, 25f);
            Assert.That(body.linearVelocity.magnitude, Is.LessThan(0.5f));
            Assert.That(Vector3.Distance(from, plane.transform.position), Is.InRange(150f, 600f));
        }

        [UnityTest]
        public IEnumerator SteersOnTheGround()
        {
            yield return Begin();
            TakeTheControls();
            plane.Input.Throttle = 0.15f;
            yield return Until(() => plane.ForwardSpeed > 6f, 10f);
            plane.Input.Throttle = 0.02f;
            plane.Input.Yaw = 1f;
            yield return Seconds(4f);
            Assert.That(plane.Heading, Is.InRange(40f, 200f), "to the right");
            Assert.That(Mathf.Abs(plane.Roll), Is.LessThan(5f));
            Vector3 drift = Vector3.Project(body.linearVelocity, plane.transform.right);
            Assert.That(drift.magnitude, Is.LessThan(1f), "the wheels do not slide");
        }

        [UnityTest]
        public IEnumerator TheEasyControlsLandByThemselves([Values(false, true)] bool reversed, [Values(-250f, 0f, 300f)] float offset)
        {
            GameSettings.EasyControls = true;
            yield return Begin();
            LandingApproach approach = runway.Approach(reversed);
            Fly(approach.PathPoint(3000f) + approach.Right * offset + Vector3.up * 40f, approach.Forward, 130f);

            yield return Until(() => landing.HasValue, 110f);
            Assert.That(plane.GetComponent<PlaneCrash>().HasCrashed, Is.False);
            Assert.That(landing.HasValue, Is.True, "it lands and stops");
            LandingReport report = landing.Value;
            Debug.Log($"Landing {report.Score}: sink {report.Sink:F2}, offset {report.Offset:F1}, past the marks {report.PastMarks:F0}, speed {plane.ForwardSpeed:F1}");
            Assert.That(report.IsOnRunway, Is.True);
            Assert.That(report.Score, Is.GreaterThanOrEqualTo(85));
        }

        [UnityTest]
        public IEnumerator ABellyLandingGoesBackToTheStart()
        {
            yield return Begin();
            TakeTheControls();
            Vector3 start = plane.transform.position;
            Fly(runway.transform.position + Vector3.up * 20f + Vector3.back * 500f, runway.transform.forward, 70f);
            yield return null;
            yield return Seconds(0.1f);
            flight.Gear.Move(down: false);
            plane.Input.Throttle = 0.2f;
            plane.Input.Pitch = 0f;
            yield return Seconds(2.5f);
            body.linearVelocity = plane.transform.forward * 55f + Vector3.down * 2f;
            plane.transform.position = new Vector3(plane.transform.position.x, 2f, plane.transform.position.z);
            plane.Input.Throttle = 0f;
            plane.Input.AirBrake = 1f;
            yield return Until(() => landing.HasValue, 90f);
            Assert.That(landing.HasValue, Is.True);
            Assert.That(landing.Value.Score, Is.EqualTo(0));

            yield return Seconds(8f);
            Assert.That(Vector3.Distance(plane.transform.position, start), Is.LessThan(2f));
            Assert.That(flight.Gear.IsOnWheels, Is.True);
        }

        [UnityTest]
        public IEnumerator ACrashGoesBackToTheStartEveryTime()
        {
            yield return Begin();
            TakeTheControls();
            Vector3 start = plane.transform.position;
            for (int i = 0; i < 4; i++)
            {
                plane.GetComponent<PlaneCrash>().Crash();
                yield return Seconds(5f);
                Assert.That(Vector3.Distance(plane.transform.position, start), Is.LessThan(2f));
                Assert.That(flight.Gear.IsOnWheels, Is.True);
                Assert.That(body.linearVelocity.magnitude, Is.LessThan(0.1f));
            }

            Assert.That(Object.FindAnyObjectByType<MatchManager>().IsDecided, Is.False);
        }

        private IEnumerator Begin()
        {
            GameSettings.GameMode = GameMode.FreeFlight;
            MatchWorld.Seed = 7;
            landing = null;
            yield return Open("CityScene");
            flight = Object.FindAnyObjectByType<FreeFlight>();
            plane = flight.GetComponent<PlaneController>();
            body = plane.GetComponent<Rigidbody>();
            runway = Object.FindAnyObjectByType<Runway>();
            flight.Judge.Landed += report => landing = report;
            yield return Seconds(0.5f);
        }

        /// <summary>The test moves the stick instead of the player.</summary>
        private void TakeTheControls()
        {
            plane.GetComponent<PlayerPlaneInput>().enabled = false;
        }

        private void Fly(Vector3 position, Vector3 direction, float speed)
        {
            Quaternion rotation = Quaternion.LookRotation(direction);
            plane.transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = direction * speed;
            body.angularVelocity = Vector3.zero;
        }

        private static IEnumerator Until(Func<bool> condition, float limit)
        {
            for (float time = 0f; time < limit && !condition(); time += Time.fixedDeltaTime)
            {
                yield return null;
            }
        }
    }
}
