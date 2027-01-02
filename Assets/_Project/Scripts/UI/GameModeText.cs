using FlightSimulator.Settings;

namespace FlightSimulator.UI
{
    /// <summary>How the menus write each <see cref="GameMode"/>.</summary>
    public static class GameModeText
    {
        /// <summary>Its name, in capitals like the rest of the menus.</summary>
        public static string Title(GameMode mode)
        {
            return mode switch
            {
                GameMode.Teams => "TEAM BATTLE",
                GameMode.FreeForAll => "FREE FOR ALL",
                GameMode.FreeFlight => "FREE FLIGHT",
                _ => "MISSION",
            };
        }

        /// <summary>What it is about, in one line.</summary>
        public static string Summary(GameMode mode)
        {
            return mode switch
            {
                GameMode.Teams => "You and your wingmen against another team of AI pilots",
                GameMode.FreeForAll => "Everyone against everyone. Be the last one flying",
                GameMode.FreeFlight => "Nobody to fight. Take off, fly over the city and come back to land",
                _ => "Shoot down every enemy over the city before you run out of lives",
            };
        }
    }
}
