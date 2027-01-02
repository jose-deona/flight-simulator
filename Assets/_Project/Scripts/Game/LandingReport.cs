using UnityEngine;

namespace FlightSimulator.Game
{
    /// <summary>How a landing went, and its mark out of 100: 40 for how softly, 30 for how centred and 30 for where it touched down.</summary>
    public readonly struct LandingReport
    {
        private const float SoftPoints = 40f;
        private const float CentrePoints = 30f;
        private const float PlacePoints = 30f;

        /// <summary>Each part gets everything up to the first number and nothing from the second one on.</summary>
        private const float SoftSink = 1.2f;
        private const float HardSink = 5f;
        private const float Centred = 3f;
        private const float AtTheEdge = 20f;
        private const float OnTheMarks = 90f;
        private const float FarFromTheMarks = 600f;

        /// <param name="sink">Speed down at the touchdown, in m/s.</param>
        /// <param name="offset">Metres from the middle of the runway.</param>
        /// <param name="pastMarks">Metres past the marks, negative before them.</param>
        /// <param name="onRunway">From the touchdown until it stopped.</param>
        /// <param name="onWheels">False for a landing with the gear up.</param>
        public LandingReport(float sink, float offset, float pastMarks, bool onRunway, bool onWheels)
        {
            Sink = Mathf.Max(0f, sink);
            Offset = Mathf.Abs(offset);
            PastMarks = pastMarks;
            IsOnRunway = onRunway;
            IsOnWheels = onWheels;

            // Out of the runway only the softness counts, and on its belly nothing does.
            float points = SoftPoints * Mathf.InverseLerp(HardSink, SoftSink, Sink);
            if (onRunway)
            {
                points += CentrePoints * Mathf.InverseLerp(AtTheEdge, Centred, Offset);
                points += PlacePoints * Mathf.InverseLerp(FarFromTheMarks, OnTheMarks, Mathf.Abs(pastMarks));
            }

            Score = onWheels ? Mathf.RoundToInt(points) : 0;
        }

        public float Sink { get; }

        public float Offset { get; }

        public float PastMarks { get; }

        public bool IsOnRunway { get; }

        public bool IsOnWheels { get; }

        /// <summary>From 0 to 100.</summary>
        public int Score { get; }
    }
}
