using FlightSimulator.Flight;
using NUnit.Framework;

namespace FlightSimulator.Tests
{
    /// <summary>What a pilot, human or not, can ask of a plane.</summary>
    public class PlaneInputTests
    {
        [Test]
        public void TheStickStaysWithinItsTravel()
        {
            PlaneInput input = new PlaneInput { Pitch = 5f, Roll = -5f, Yaw = 1.5f };

            Assert.That(input.Pitch, Is.EqualTo(1f));
            Assert.That(input.Roll, Is.EqualTo(-1f));
            Assert.That(input.Yaw, Is.EqualTo(1f));
        }

        [Test]
        public void TheThrottleAndTheBrakeGoFromNothingToFull()
        {
            PlaneInput input = new PlaneInput { Throttle = 2f, AirBrake = -1f };

            Assert.That(input.Throttle, Is.EqualTo(1f));
            Assert.That(input.AirBrake, Is.EqualTo(0f));
        }

        [Test]
        public void LettingGoOfTheControlsKeepsTheThrottle()
        {
            PlaneInput input = new PlaneInput
            {
                Pitch = 1f, Roll = 1f, Yaw = 1f, Throttle = 0.7f, AirBrake = 1f, FireGun = true, FireMissile = true, DropFlares = true
            };

            input.ReleaseControls();

            Assert.That(input.Throttle, Is.EqualTo(0.7f));
            Assert.That(new[] { input.Pitch, input.Roll, input.Yaw, input.AirBrake }, Is.All.EqualTo(0f));
            Assert.That(input.FireGun || input.FireMissile || input.DropFlares, Is.False);
        }
    }
}
