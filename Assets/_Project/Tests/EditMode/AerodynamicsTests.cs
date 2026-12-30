using FlightSimulator.Flight;
using NUnit.Framework;
using UnityEngine;

namespace FlightSimulator.Tests
{
    /// <summary>The maths of the realistic flight model, without a plane or a scene.</summary>
    public class AerodynamicsTests
    {
        private const float Mass = 9000f;
        private const float MaxThrust = 100000f;
        private const float Gravity = 9.81f;
        private const float DeltaTime = 0.02f;

        private Airframe airframe;

        [SetUp]
        public void SetUp()
        {
            airframe = new Airframe();
        }

        [Test]
        public void AirGetsThinnerWithHeight()
        {
            Assert.That(Aerodynamics.AirDensity(0f), Is.EqualTo(1.225f).Within(1e-4f));
            Assert.That(Aerodynamics.AirDensity(Aerodynamics.ScaleHeight), Is.EqualTo(1.225f / Mathf.Exp(1f)).Within(1e-4f));
        }

        [Test]
        public void AirIsNoDenserBelowTheGround()
        {
            Assert.That(Aerodynamics.AirDensity(-500f), Is.EqualTo(Aerodynamics.AirDensity(0f)));
        }

        [Test]
        public void LiftDoublesWithTheAngleBeforeTheStall()
        {
            float small = Aerodynamics.LiftCoefficient(airframe, 5f * Mathf.Deg2Rad);
            float big = Aerodynamics.LiftCoefficient(airframe, 10f * Mathf.Deg2Rad);

            Assert.That(small, Is.GreaterThan(0f));
            Assert.That(big, Is.EqualTo(2f * small).Within(1e-4f));
        }

        [Test]
        public void LiftFallsPastTheStallAngle()
        {
            float most = Aerodynamics.LiftCoefficient(airframe, airframe.StallAngle * Mathf.Deg2Rad);

            Assert.That(Aerodynamics.LiftCoefficient(airframe, (airframe.StallAngle + 10f) * Mathf.Deg2Rad), Is.LessThan(0.8f * most));
            Assert.That(Aerodynamics.LiftCoefficient(airframe, 90f * Mathf.Deg2Rad), Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void PushingTheNoseDownGivesTheSameLiftDownwards([Values(3f, 15f, 30f, 60f)] float degrees)
        {
            float up = Aerodynamics.LiftCoefficient(airframe, degrees * Mathf.Deg2Rad);
            float down = Aerodynamics.LiftCoefficient(airframe, -degrees * Mathf.Deg2Rad);

            Assert.That(down, Is.EqualTo(-up).Within(1e-5f));
        }

        [Test]
        public void AtTheStallSpeedTheWingsJustHoldThePlane()
        {
            float speed = Aerodynamics.StallSpeed(airframe, Mass, Gravity);
            float lift = Aerodynamics.LiftCoefficient(airframe, airframe.AlphaLimit * Mathf.Deg2Rad);
            float force = 0.5f * Aerodynamics.SeaLevelDensity * speed * speed * airframe.WingArea * lift;

            Assert.That(force, Is.EqualTo(Mass * Gravity).Within(0.1f).Percent);
        }

        [Test]
        public void FourTimesTheWeightStallsAtTwiceTheSpeed()
        {
            float light = Aerodynamics.StallSpeed(airframe, Mass, Gravity);
            float heavy = Aerodynamics.StallSpeed(airframe, 4f * Mass, Gravity);

            Assert.That(heavy, Is.EqualTo(2f * light).Within(0.01f));
        }

        [Test]
        public void DragGrowsWithLiftAndNearTheSpeedOfSound()
        {
            float cruising = Aerodynamics.DragCoefficient(airframe, 0f, 0f, 0f, 0.5f);

            Assert.That(cruising, Is.EqualTo(airframe.ZeroLiftDrag).Within(1e-5f));
            Assert.That(Aerodynamics.DragCoefficient(airframe, 1f, 0f, 0f, 0.5f), Is.EqualTo(cruising + airframe.InducedDrag).Within(1e-5f));
            Assert.That(Aerodynamics.DragCoefficient(airframe, 0f, 0f, 0f, 1.2f), Is.EqualTo(cruising + airframe.WaveDrag).Within(1e-5f));
        }

        [TestCase(0f, 0f, 1f, Description = "Level flight")]
        [TestCase(60f, 0f, 2f, Description = "A 60 degree bank")]
        [TestCase(180f, 0f, -1f, Description = "Upside down")]
        [TestCase(90f, 0f, 0f, Description = "On its side")]
        [TestCase(0f, 90f, 0f, Description = "Straight up")]
        public void ACentredStickHoldsTheFlightPath(float bank, float climb, float expected)
        {
            float held = Aerodynamics.HoldLoadFactor(Mathf.Cos(bank * Mathf.Deg2Rad), Mathf.Cos(climb * Mathf.Deg2Rad));

            Assert.That(held, Is.EqualTo(expected).Within(1e-3f));
        }

        [Test]
        public void ThePilotFeelsOneGInLevelFlightAndNoneInFreeFall()
        {
            Vector3 gravity = Vector3.down * Gravity;

            Assert.That(Aerodynamics.LoadFactor(Vector3.zero, DeltaTime, Vector3.up, gravity), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Aerodynamics.LoadFactor(gravity * DeltaTime, DeltaTime, Vector3.up, gravity), Is.EqualTo(0f).Within(1e-4f));
        }

        [TestCase(0f, 1f)]
        [TestCase(1f, 9f)]
        [TestCase(-1f, -3f)]
        public void TheStickAsksForGWithinTheLimits(float stick, float expected)
        {
            AirframeResponse response = Step(LevelFlight(200f), new PlaneInput { Pitch = stick });

            Assert.That(response.CommandedLoadFactor, Is.EqualTo(expected).Within(1e-2f));
        }

        [Test]
        public void TheEngineAndTheAirBrakeTakeAMomentToMove()
        {
            AirframeResponse response = Step(LevelFlight(200f), new PlaneInput { Throttle = 1f, AirBrake = 1f });

            Assert.That(response.EnginePower, Is.InRange(0.001f, 0.1f));
            Assert.That(response.AirBrake, Is.InRange(0.001f, 0.1f));
        }

        [Test]
        public void TheAirBrakePushesBackwards()
        {
            AirframeState closed = LevelFlight(200f);
            AirframeState open = closed;
            open.AirBrake = 1f;

            float forceClosed = Step(closed, new PlaneInput()).LocalForce.z;
            float forceOpen = Step(open, new PlaneInput { AirBrake = 1f }).LocalForce.z;

            Assert.That(forceOpen, Is.LessThan(2f * forceClosed), "the drag of both, which is negative");
        }

        [Test]
        public void TheEngineIsWeakerHighUp()
        {
            AirframeState low = LevelFlight(0.1f);
            low.EnginePower = 1f;
            AirframeState high = low;
            high.Altitude = 8500f;
            PlaneInput input = new PlaneInput { Throttle = 1f };

            Assert.That(Step(low, input).LocalForce.z, Is.EqualTo(MaxThrust).Within(1f));
            Assert.That(Step(high, input).LocalForce.z, Is.EqualTo(MaxThrust / Mathf.Exp(1f)).Within(1f));
        }

        private AirframeResponse Step(AirframeState state, PlaneInput input)
        {
            return Aerodynamics.Step(airframe, Mass, MaxThrust, state, input, DeltaTime);
        }

        private static AirframeState LevelFlight(float speed)
        {
            return new AirframeState
            {
                LocalVelocity = Vector3.forward * speed,
                LocalGravity = Vector3.down * Gravity
            };
        }
    }
}
