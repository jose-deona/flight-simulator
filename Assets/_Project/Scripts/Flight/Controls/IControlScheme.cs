namespace FlightSimulator.Flight
{
    /// <summary>
    /// How what the player does with the controls becomes the orders of the plane (Strategy pattern).
    /// <see cref="PlayerPlaneInput"/> picks one from the Options: <see cref="DirectControls"/> or <see cref="AimControls"/>.
    /// </summary>
    public interface IControlScheme
    {
        /// <summary>Reads the controls and writes the plane's orders for this frame.</summary>
        void Fly(PlaneInput input, float deltaTime);

        /// <summary>Forgets what it was doing: the plane is about to be somewhere else, or somebody else flew it.</summary>
        void Reset();
    }
}
