using FlightSimulator.Flight;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// Altitude in metres, like the HUD. The needle goes once round every 1000 m, numbered in
    /// hundreds, and the digits give the whole altitude.
    /// </summary>
    public class Altimeter : NeedleGauge
    {
        public Altimeter(float size)
            : base("ALT", "m", size, fullScale: 1000f, divisions: 10, numberScale: 100f, sweep: 360f, wraps: true)
        {
        }

        protected override float ReadValue(PlaneController plane)
        {
            return plane.Altitude;
        }
    }
}
