namespace FlightSimulator.Settings
{
    /// <summary>Who fights whom in a match, if anyone does. Chosen in the main menu.</summary>
    public enum GameMode
    {
        /// <summary>The player alone against the trained pilots and the target drones.</summary>
        Mission = 0,

        /// <summary>Two teams: the player and AI wingmen against AI pilots.</summary>
        Teams = 1,

        /// <summary>Everyone against everyone.</summary>
        FreeForAll = 2,

        /// <summary>Nobody to fight: the player takes off from the runway, flies over the city and lands.</summary>
        FreeFlight = 3,
    }
}
