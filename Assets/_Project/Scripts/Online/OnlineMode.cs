namespace FlightSimulator.Online
{
    /// <summary>Who fights whom in an online game. The host chooses it while everyone waits in the menu.</summary>
    public enum OnlineMode : byte
    {
        /// <summary>Everyone against everyone, players and AIs.</summary>
        FreeForAll = 0,

        /// <summary>All the players together against the AIs.</summary>
        PlayersAgainstAI = 1,

        /// <summary>Two teams, with players and AIs in each.</summary>
        Teams = 2,
    }
}
