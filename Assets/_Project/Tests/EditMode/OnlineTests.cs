using FlightSimulator.Online;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FlightSimulator.Tests
{
    /// <summary>How the plane of another player is drawn from the states that arrive late, and what travels in each one.</summary>
    public class OnlineTests
    {
        private RemoteMotion motion;

        [SetUp]
        public void SetUp()
        {
            motion = new RemoteMotion();
        }

        [Test]
        public void APlaneGoesOnFromItsLastState()
        {
            motion.Receive(State(10d, Vector3.zero), 10d, out bool jumped);

            Assert.That(jumped, Is.True, "the first state puts the plane in its place");
            AssertPosition(10.1d, new Vector3(0f, 0f, 30f));
        }

        [Test]
        public void ATurnIsOnlyTrustedForHalfASecond()
        {
            PlaneState state = State(0d, Vector3.zero);
            state.AngularVelocity = Vector3.up;
            motion.Receive(state, 0d, out _);

            Assert.That(HeadingAt(0.5d), Is.EqualTo(0.5f * Mathf.Rad2Deg).Within(0.01f));
            Assert.That(HeadingAt(3d), Is.EqualTo(0.5f * Mathf.Rad2Deg).Within(0.01f));
        }

        [Test]
        public void AStateThatArrivesLateIsIgnored()
        {
            motion.Receive(State(10d, Vector3.zero), 10d, out _);

            Assert.That(motion.Receive(State(9.9d, Vector3.one * 50f), 10.1d, out bool jumped), Is.False);
            Assert.That(jumped, Is.False);
            Assert.That(motion.Last.Time, Is.EqualTo(10d));
        }

        [Test]
        public void ASmallMistakeFadesOutWithoutAJump()
        {
            motion.Receive(State(0d, Vector3.zero), 0d, out _);

            // The plane was 10 m to the right of the guess.
            motion.Receive(State(1d, new Vector3(10f, 0f, 300f)), 1d, out bool jumped);

            Assert.That(jumped, Is.False);
            AssertPosition(1d, new Vector3(0f, 0f, 300f));

            motion.Correct(0.15f);
            AssertPosition(1d, new Vector3(10f - 10f / Mathf.Exp(1f), 0f, 300f));

            motion.Correct(5f);
            AssertPosition(1d, new Vector3(10f, 0f, 300f));
        }

        [Test]
        public void ABigMistakePutsThePlaneInItsPlace()
        {
            motion.Receive(State(0d, Vector3.zero), 0d, out _);
            motion.Receive(State(1d, new Vector3(200f, 0f, 300f)), 1d, out bool jumped);

            Assert.That(jumped, Is.True);
            AssertPosition(1d, new Vector3(200f, 0f, 300f));
        }

        [Test]
        public void ARespawnIsNotDrawnAsAFlight()
        {
            motion.Receive(State(0d, Vector3.zero), 0d, out _);
            PlaneState respawned = State(1d, new Vector3(20f, 0f, 300f));
            respawned.Life = 1;
            motion.Receive(respawned, 1d, out bool jumped);

            Assert.That(jumped, Is.True);
            AssertPosition(1d, respawned.Position);
        }

        [Test]
        public void AStateArrivesAsItWasSent()
        {
            PlaneState sent = State(1234.5d, new Vector3(1f, 2f, 3f));
            sent.Acceleration = new Vector3(4f, 5f, 6f);
            sent.AngularVelocity = new Vector3(0.1f, 0.2f, 0.3f);
            sent.Throttle = 1f;
            sent.Pitch = -1f;
            sent.Roll = 0.5f;
            sent.Health = 0.4f;
            sent.Firing = true;
            sent.Protected = true;
            sent.Life = 255;

            PlaneState got = SendAndReceive(sent);

            Assert.That(got.Time, Is.EqualTo(sent.Time));
            Assert.That(got.Position, Is.EqualTo(sent.Position));
            Assert.That(got.Velocity, Is.EqualTo(sent.Velocity));
            Assert.That(got.Acceleration, Is.EqualTo(sent.Acceleration));
            Assert.That(got.AngularVelocity, Is.EqualTo(sent.AngularVelocity));
            Assert.That(got.Throttle, Is.EqualTo(1f));
            Assert.That(got.Pitch, Is.EqualTo(-1f));
            Assert.That(got.Roll, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(got.Health, Is.EqualTo(0.4f).Within(0.01f));
            Assert.That((got.Crashed, got.Firing, got.Protected), Is.EqualTo((false, true, true)));
            Assert.That(got.Life, Is.EqualTo(255));
        }

        [Test]
        public void APlaneWithAlmostNoHealthIsNotShownAsDown()
        {
            PlaneState sent = State(0d, Vector3.zero);
            sent.Health = 0.001f;

            Assert.That(SendAndReceive(sent).Health, Is.GreaterThan(0f));
        }

        private static PlaneState State(double time, Vector3 position)
        {
            return new PlaneState { Time = time, Position = position, Rotation = Quaternion.identity, Velocity = Vector3.forward * 300f };
        }

        private static PlaneState SendAndReceive(PlaneState state)
        {
            using FastBufferWriter writer = new FastBufferWriter(256, Allocator.Temp);
            writer.WriteNetworkSerializable(state);
            using FastBufferReader reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out PlaneState received);
            return received;
        }

        private float HeadingAt(double time)
        {
            motion.At(time, out _, out Quaternion rotation);
            return rotation.eulerAngles.y;
        }

        private void AssertPosition(double time, Vector3 expected)
        {
            motion.At(time, out Vector3 position, out _);
            Assert.That(Vector3.Distance(position, expected), Is.LessThan(0.01f), $"at {position}, expected {expected}");
        }
    }
}
