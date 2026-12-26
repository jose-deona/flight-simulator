using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Works out where a plane flown on another computer is right now (dead reckoning). Its states
    /// arrive late: at 300 m/s, 100 ms of delay is 30 m. So instead of drawing the last one, the
    /// motion goes on from it with the speed, the acceleration and the turn rate it had.
    ///
    /// When the next state shows that the guess was a bit off, the difference is not corrected at
    /// once, which would be a jump: it is kept and fades out in a fraction of a second.
    /// It is plain maths, without a scene or a network, so it can be checked on its own.
    /// </summary>
    public sealed class RemoteMotion
    {
        /// <summary>Seconds in which most of a correction is made.</summary>
        private const float CorrectionTime = 0.15f;

        /// <summary>
        /// Seconds the turn is trusted for. A pilot changes their mind faster than that, so after it
        /// the plane goes straight on until news arrive.
        /// </summary>
        private const float LongestTurn = 0.5f;

        /// <summary>A correction longer than this (m) is no longer a small mistake: the plane is put in its place.</summary>
        private const float LongestCorrection = 150f;

        private PlaneState last;
        private Vector3 positionError;
        private Quaternion rotationError = Quaternion.identity;

        /// <summary>True once a state has arrived, so there is something to draw.</summary>
        public bool HasState { get; private set; }

        /// <summary>The latest state received.</summary>
        public PlaneState Last => last;

        /// <summary>
        /// Takes a state that has just arrived. Returns false when it is older than the one it has,
        /// which happens because the states travel without guarantees, and then ignores it.
        /// </summary>
        /// <param name="now">The shared time now (s).</param>
        /// <param name="jumped">True when the plane has to be put in its new place, instead of flying there.</param>
        public bool Receive(in PlaneState state, double now, out bool jumped)
        {
            jumped = false;
            if (HasState && state.Time <= last.Time)
            {
                return false;
            }

            jumped = !HasState || state.Life != last.Life;
            Vector3 drawnPosition = Vector3.zero;
            Quaternion drawnRotation = Quaternion.identity;
            if (!jumped)
            {
                At(now, out drawnPosition, out drawnRotation);
            }

            last = state;
            HasState = true;
            positionError = Vector3.zero;
            rotationError = Quaternion.identity;
            if (jumped)
            {
                return true;
            }

            At(now, out Vector3 position, out Quaternion rotation);
            if ((drawnPosition - position).sqrMagnitude > LongestCorrection * LongestCorrection)
            {
                jumped = true;
                return true;
            }

            positionError = drawnPosition - position;
            rotationError = drawnRotation * Quaternion.Inverse(rotation);
            return true;
        }

        /// <summary>Lets time pass for the correction: a bit less of the old mistake is left.</summary>
        public void Correct(float deltaTime)
        {
            float left = Mathf.Exp(-deltaTime / CorrectionTime);
            positionError *= left;
            rotationError = Quaternion.Slerp(Quaternion.identity, rotationError, left);
        }

        /// <summary>Where to draw the plane at one moment of the shared time.</summary>
        public void At(double time, out Vector3 position, out Quaternion rotation)
        {
            // The clocks do not agree to the millisecond, so with little delay a state can come from slightly
            // later than now. Then this goes back from it, with the same maths.
            float age = (float)(time - last.Time);
            float turning = Mathf.Clamp(age, -LongestTurn, LongestTurn);

            // While turning, the speed changes steadily; after that it stays as it was left.
            Vector3 speedAfterTurn = last.Velocity + last.Acceleration * turning;
            position = last.Position
                + (last.Velocity + speedAfterTurn) * (0.5f * turning)
                + speedAfterTurn * (age - turning)
                + positionError;

            float turnRate = last.AngularVelocity.magnitude;
            Quaternion turned = turnRate > 1e-4f
                ? Quaternion.AngleAxis(turnRate * turning * Mathf.Rad2Deg, last.AngularVelocity / turnRate)
                : Quaternion.identity;
            rotation = rotationError * turned * last.Rotation;
        }
    }
}
