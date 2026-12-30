using System.Collections;
using FlightSimulator.Flight;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FlightSimulator.Tests
{
    /// <summary>The player's plane really flying, with the physics of the game.</summary>
    public class FlightTests : PlayModeTest
    {
        private static readonly Vector3 HighUp = new Vector3(0f, 2000f, 0f);

        [UnityTest]
        public IEnumerator FliesStraightAndLevelByItself()
        {
            PlaneController plane = SpawnPlane(HighUp, 200f);

            yield return Seconds(20f);

            Assert.That(plane.Altitude, Is.EqualTo(HighUp.y).Within(25f));
            Assert.That(plane.Roll, Is.EqualTo(0f).Within(1f));
            Assert.That(plane.Heading, Is.EqualTo(0f).Within(1f).Or.EqualTo(360f).Within(1f));
            Assert.That(plane.IsStalled, Is.False);
        }

        [UnityTest]
        public IEnumerator PullingClimbsAndPushingDives()
        {
            PlaneController plane = SpawnPlane(HighUp, 200f);

            plane.Input.Pitch = 0.3f;
            yield return Seconds(1f);
            Assert.That(plane.Pitch, Is.GreaterThan(5f));
            Assert.That(plane.Altitude, Is.GreaterThan(HighUp.y));

            plane.Input.Pitch = -0.8f;
            yield return Seconds(2f);
            Assert.That(plane.Pitch, Is.LessThan(-5f));
        }

        [UnityTest]
        public IEnumerator BankingTurnsThePlane()
        {
            PlaneController plane = SpawnPlane(HighUp, 200f);

            plane.Input.Roll = 0.5f;
            yield return Until(() => plane.Roll > 55f, 3f);
            Assert.That(plane.Roll, Is.GreaterThan(55f), "the stick to the right puts the right wing down");

            plane.Input.Roll = 0f;
            yield return Seconds(5f);
            Assert.That(plane.Heading, Is.InRange(10f, 120f), "and the plane turns right");
            Assert.That(plane.Altitude, Is.EqualTo(HighUp.y).Within(60f), "without losing height");
        }

        [UnityTest]
        public IEnumerator TheThrottleSpeedsUpAndTheAirBrakeSlowsDown()
        {
            PlaneController plane = SpawnPlane(HighUp, 200f);
            plane.Input.Throttle = 1f;
            yield return Seconds(10f);
            float fast = plane.ForwardSpeed;
            Assert.That(fast, Is.GreaterThan(210f));

            plane.Input.Throttle = 0f;
            plane.Input.AirBrake = 1f;
            yield return Seconds(5f);
            Assert.That(plane.ForwardSpeed, Is.LessThan(0.8f * fast));
        }

        [UnityTest]
        public IEnumerator StallsWhenTooSlowAndRecoversByItself()
        {
            PlaneController plane = SpawnPlane(HighUp, 25f);
            yield return Seconds(0.5f);
            Assert.That(plane.ForwardSpeed, Is.LessThan(plane.StallSpeed));
            Assert.That(plane.IsStalled, Is.True);

            yield return Seconds(20f);
            Assert.That(plane.Altitude, Is.LessThan(HighUp.y - 20f), "a stalled plane loses height");
            Assert.That(plane.IsStalled, Is.False);
            Assert.That(plane.ForwardSpeed, Is.GreaterThan(plane.StallSpeed));
            Assert.That(plane.Altitude, Is.GreaterThan(500f), "and does not fall all the way");
        }

        [UnityTest]
        public IEnumerator AFullPullStopsAtTheLimits([Values(100f, 280f)] float speed)
        {
            PlaneController plane = SpawnPlane(HighUp, speed);
            Rigidbody body = plane.GetComponent<Rigidbody>();
            Airframe airframe = plane.Stats.Airframe;
            plane.Input.Throttle = 1f;
            yield return Seconds(1f);
            plane.Input.Pitch = 1f;

            float mostG = 0f;
            float mostAngle = 0f;
            Vector3 velocity = body.linearVelocity;
            for (float time = 0f; time < 2f; time += Time.fixedDeltaTime)
            {
                yield return null;
                mostG = Mathf.Max(mostG, Aerodynamics.LoadFactor(body.linearVelocity - velocity, Time.fixedDeltaTime, plane.transform.up, Physics.gravity));
                mostAngle = Mathf.Max(mostAngle, plane.AngleOfAttack);
                velocity = body.linearVelocity;
            }

            // Fast, the limit is the g; slow, the angle of attack, so the pilot cannot stall the plane by pulling.
            bool fast = speed > 200f;
            Assert.That(mostG, fast ? Is.EqualTo(airframe.MaxLoadFactor).Within(0.5f) : Is.LessThan(airframe.MaxLoadFactor - 1f));
            Assert.That(mostAngle, fast ? Is.LessThan(airframe.AlphaLimit - 5f) : Is.InRange(airframe.AlphaLimit - 2f, airframe.StallAngle));
        }

        [UnityTest]
        public IEnumerator TheSimpleModelAlsoFliesAndStalls()
        {
            PlaneController plane = SpawnPlane(HighUp, 100f, prefabName: "TargetDrone");
            Assert.That(plane.Stats.Model, Is.EqualTo(FlightModelKind.Arcade));

            yield return Seconds(3f);
            Assert.That(plane.IsStalled, Is.False);
            Assert.That(plane.Altitude, Is.GreaterThan(HighUp.y - 100f));

            plane.Input.Throttle = 0f;
            plane.GetComponent<Rigidbody>().linearVelocity = plane.transform.forward * 20f;
            yield return null;
            Assert.That(plane.IsStalled, Is.True);
        }

        /// <summary>Lets the game run until something happens, but not for ever.</summary>
        private static IEnumerator Until(System.Func<bool> happened, float mostSeconds)
        {
            for (float time = 0f; time < mostSeconds && !happened(); time += Time.fixedDeltaTime)
            {
                yield return null;
            }
        }
    }
}
