namespace FlightSimulator.Flight
{
    /// <summary>
    /// A part of a plane that has to be put back as new when the plane respawns: the airframe,
    /// the health, the weapons. <see cref="PlaneRespawn"/> calls every one it finds on the plane,
    /// so a new part only implements this interface and the respawn code never changes.
    /// </summary>
    public interface IRespawnable
    {
        /// <summary>Back to the state the part had when the scene started.</summary>
        void OnRespawn();
    }
}
