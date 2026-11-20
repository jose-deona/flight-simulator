using FlightSimulator.Flight;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// One instrument of the cockpit panel. The panel calls <see cref="Refresh"/> every frame
    /// with the plane, so every instrument reads the same data as the HUD, straight from the
    /// flight model, and the panel does not need to know what each one shows.
    /// </summary>
    public interface ICockpitInstrument
    {
        /// <summary>Reads what the instrument shows from <paramref name="plane"/> and redraws it.</summary>
        void Refresh(PlaneController plane);
    }
}
