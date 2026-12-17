namespace FlightSimulator.Flight
{
    /// <summary>Which <see cref="IFlightModel"/> a plane flies with.</summary>
    public enum FlightModelKind
    {
        /// <summary>Simple and forgiving: the plane turns at fixed rates and goes where the nose points (<see cref="ArcadeFlightModel"/>).</summary>
        Arcade,

        /// <summary>Lift, drag and thrust from the speed and the angle of attack, flown through a fly-by-wire computer (<see cref="AerodynamicFlightModel"/>).</summary>
        Aerodynamic
    }
}
