using FlightSimulator.Flight;
using FlightSimulator.Game;
using NUnit.Framework;
using UnityEngine;

namespace FlightSimulator.Tests
{
    /// <summary>The way down to a runway and the mark of a landing.</summary>
    public class LandingTests
    {
        private static readonly Vector3 Touchdown = new Vector3(1000f, 0f, -2000f);
        private static readonly LandingApproach Approach = new LandingApproach(Touchdown, Vector3.forward);

        [Test]
        public void MeasuresFromTheTouchdown()
        {
            Vector3 position = Touchdown + new Vector3(30f, 100f, -1500f);
            Assert.That(Approach.DistanceFrom(position), Is.EqualTo(1500f).Within(0.01f));
            Assert.That(Approach.OffsetOf(position), Is.EqualTo(30f).Within(0.01f));
        }

        [Test]
        public void OnlyAPlaneFlyingToTheRunwayIsComingIn()
        {
            Vector3 onThePath = Approach.PathPoint(2000f);
            Assert.That(Approach.IsComingIn(onThePath, Vector3.forward * 70f), Is.True);
            Assert.That(Approach.IsComingIn(onThePath, Vector3.back * 70f), Is.False, "flying away");
            Assert.That(Approach.IsComingIn(onThePath + Vector3.up * 800f, Vector3.forward * 70f), Is.False, "too high");
            Assert.That(Approach.IsComingIn(onThePath + Vector3.right * 2000f, Vector3.forward * 70f), Is.False, "too far to the side");
            Assert.That(Approach.IsComingIn(Touchdown + Vector3.forward * 200f, Vector3.forward * 70f), Is.False, "taking off");
        }

        [Test]
        public void GuidesBackToThePath()
        {
            Vector3 onThePath = Approach.PathPoint(2000f);
            Assert.That(AimSteering.Climb(Approach.Guide(onThePath, 66f)), Is.EqualTo(-LandingApproach.PathAngle).Within(0.1f));
            Assert.That(AimSteering.Climb(Approach.Guide(onThePath + Vector3.up * 10f, 66f)), Is.LessThan(-LandingApproach.PathAngle - 1f));
            Assert.That(AimSteering.Climb(Approach.Guide(onThePath + Vector3.down * 10f, 66f)), Is.GreaterThan(-LandingApproach.PathAngle + 1f));
            Assert.That(AimSteering.Heading(Approach.Guide(onThePath + Vector3.right * 100f, 66f)), Is.InRange(-35f, -5f), "to the left");
            Assert.That(AimSteering.Heading(Approach.Guide(onThePath + Vector3.left * 100f, 66f)), Is.InRange(5f, 35f), "to the right");
        }

        [Test]
        public void LevelsOffCloseToTheGround()
        {
            float high = -66f * Approach.Guide(Touchdown + Vector3.up * 6f, 66f).y;
            float low = -66f * Approach.Guide(Touchdown + Vector3.up * 1f, 66f).y;
            Assert.That(high, Is.GreaterThan(low));
            Assert.That(low, Is.InRange(0.3f, 1.2f), "it touches down softly");
        }

        [Test]
        public void ASoftCentredLandingOnTheMarksIsPerfect()
        {
            Assert.That(new LandingReport(0.8f, 1f, 40f, true, true).Score, Is.EqualTo(100));
        }

        [Test]
        public void EachMistakeCostsPoints()
        {
            Assert.That(new LandingReport(3f, 1f, 40f, true, true).Score, Is.InRange(70, 90), "hard");
            Assert.That(new LandingReport(0.8f, -12f, 40f, true, true).Score, Is.InRange(70, 95), "to one side");
            Assert.That(new LandingReport(0.8f, 1f, 350f, true, true).Score, Is.InRange(70, 95), "too long");
            Assert.That(new LandingReport(0.8f, 1f, 40f, false, true).Score, Is.EqualTo(40), "off the runway");
            Assert.That(new LandingReport(0.8f, 1f, 40f, true, false).Score, Is.EqualTo(0), "without wheels");
        }
    }
}
