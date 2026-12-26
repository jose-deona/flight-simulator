using System.Text;

namespace FlightSimulator.Settings
{
    /// <summary>
    /// What a player can be called online. The names of the others come from their computers, so they
    /// are cleaned here too before they are shown.
    /// </summary>
    public static class Nickname
    {
        public const int LongestLength = 10;

        /// <summary>Letters a nickname can have, besides spaces in the middle.</summary>
        public const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789ÑÁÉÍÓÚÜ";

        /// <summary>The name in capitals, without anything it cannot have and not too long. Empty when nothing is left.</summary>
        public static string Clean(string name)
        {
            var clean = new StringBuilder();
            foreach (char letter in (name ?? "").Trim().ToUpperInvariant())
            {
                if (clean.Length < LongestLength && (letter == ' ' || Letters.IndexOf(letter) >= 0))
                {
                    clean.Append(letter);
                }
            }

            return clean.ToString().Trim();
        }
    }
}
