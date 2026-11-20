using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// Airspeed in km/h, like the HUD, from 0 to 1200, with the speeds below the stall speed
    /// marked in red so the pilot sees how close the plane is to losing its lift.
    /// </summary>
    public class AirspeedIndicator : NeedleGauge
    {
        private const float MetresPerSecondToKmPerHour = 3.6f;

        private float stallSpeed;

        public AirspeedIndicator(float size)
            : base("SPD", "km/h", size, fullScale: 1200f, divisions: 6, numberScale: 10f, sweep: 300f, wraps: false)
        {
        }

        protected override float ReadValue(PlaneController plane)
        {
            stallSpeed = plane.Stats != null ? plane.Stats.StallSpeed * MetresPerSecondToKmPerHour : 0f;
            return Mathf.Max(0f, plane.ForwardSpeed * MetresPerSecondToKmPerHour);
        }

        protected override void DrawBands(Painter2D painter, Vector2 centre, float radius)
        {
            if (stallSpeed > 0f)
            {
                Band(painter, centre, radius, 0f, stallSpeed, Warning);
            }
        }
    }
}
