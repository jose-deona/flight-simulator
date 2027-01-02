using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// The way down to one end of a runway, with nothing of the scene in it: a straight path that meets the ground a
    /// little before the marks, because the plane levels off over the last metres and floats on to them.
    /// </summary>
    public readonly struct LandingApproach
    {
        /// <summary>Slope of the path, in degrees.</summary>
        public const float PathAngle = 3.5f;

        /// <summary>Speed to come in at, in m/s: about 1.6 times the stall speed of the fighter.</summary>
        public const float Speed = 66f;

        /// <summary>Metres the plane floats from where the path meets the ground.</summary>
        private const float FloatDistance = 170f;

        /// <summary>Farthest from the touchdown, and furthest past it, that still counts as being on the way down.</summary>
        private const float MaxDistance = 4500f;
        private const float MinDistance = 500f;

        /// <summary>Room to the sides of the path and over it, in metres, and how much it widens per metre of distance.</summary>
        private const float SideRoom = 80f;
        private const float SideWidening = 0.35f;
        private const float HeightRoom = 90f;
        private const float HeightWidening = 0.11f;
        private const float MaxHeadingError = 60f;

        /// <summary>How far ahead on the centre line it aims, in metres, and the sharpest angle it comes back to it at.</summary>
        private const float SideLead = 330f;
        private const float MaxSideAngle = 35f;

        /// <summary>Degrees of slope added for each metre off the path, and the limits of the climb.</summary>
        private const float HeightGain = 0.2f;
        private const float SteepestDescent = -8f;
        private const float HighestClimb = 1f;

        /// <summary>Levelling off: the sink, in m/s, for each metre left, and the sink it touches down with.</summary>
        private const float FlareRate = 0.45f;
        private const float TouchdownSink = 0.9f;

        /// <param name="touchdown">Where the plane should touch down.</param>
        /// <param name="forward">Direction of the landing, level.</param>
        public LandingApproach(Vector3 touchdown, Vector3 forward)
        {
            Touchdown = touchdown;
            Forward = forward;
            Right = Vector3.Cross(Vector3.up, forward);
        }

        public Vector3 Touchdown { get; }

        public Vector3 Forward { get; }

        public Vector3 Right { get; }

        /// <summary>Metres left to the touchdown along the runway. Negative past it.</summary>
        public float DistanceFrom(Vector3 position) => Vector3.Dot(Touchdown - position, Forward);

        /// <summary>Metres to the right of the middle of the runway. Negative to the left.</summary>
        public float OffsetOf(Vector3 position) => Vector3.Dot(position - Touchdown, Right);

        /// <summary>The point of the path this many metres before it meets the ground.</summary>
        public Vector3 PathPoint(float distance)
        {
            return Touchdown - Forward * (distance + FloatDistance) + Vector3.up * (distance * Mathf.Tan(PathAngle * Mathf.Deg2Rad));
        }

        /// <summary>If a plane is coming in to land: in front of the runway, low enough and flying towards it.</summary>
        public bool IsComingIn(Vector3 position, Vector3 velocity)
        {
            float distance = DistanceFrom(position);
            Vector3 level = Vector3.ProjectOnPlane(velocity, Vector3.up);
            return distance > MinDistance && distance < MaxDistance
                && Mathf.Abs(OffsetOf(position)) < SideRoom + SideWidening * distance
                && position.y - Touchdown.y < HeightRoom + HeightWidening * distance
                && Vector3.Angle(level, Forward) < MaxHeadingError;
        }

        /// <summary>The direction to fly to come down the path, level off and touch down.</summary>
        /// <param name="wheels">The point of the plane that touches the ground first.</param>
        public Vector3 Guide(Vector3 wheels, float speed)
        {
            float side = Mathf.Clamp(-Mathf.Atan2(OffsetOf(wheels), SideLead) * Mathf.Rad2Deg, -MaxSideAngle, MaxSideAngle);
            float height = wheels.y - Touchdown.y;
            float wantedHeight = Mathf.Max(0f, DistanceFrom(wheels) - FloatDistance) * Mathf.Tan(PathAngle * Mathf.Deg2Rad);
            float climb = Mathf.Clamp((wantedHeight - height) * HeightGain - PathAngle, SteepestDescent, HighestClimb);

            // Never faster down than what is left to the ground allows.
            float sink = Mathf.Max(TouchdownSink, height * FlareRate);
            climb = Mathf.Max(climb, -Mathf.Asin(Mathf.Clamp01(sink / Mathf.Max(speed, 1f))) * Mathf.Rad2Deg);
            return AimSteering.Direction(AimSteering.Heading(Forward) + side, climb);
        }
    }
}
