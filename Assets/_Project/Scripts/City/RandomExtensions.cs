namespace FlightSimulator.City
{
    /// <summary>
    /// Helpers on System.Random. The city uses its own seeded System.Random instead of
    /// UnityEngine.Random so the same seed always builds the same city, whatever
    /// other scripts do with Unity's global random state.
    /// </summary>
    public static class RandomExtensions
    {
        /// <summary>Random float between min and max.</summary>
        public static float Range(this System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }

        /// <summary>Random int between min and max, both included.</summary>
        public static int RangeInclusive(this System.Random random, int min, int max)
        {
            return random.Next(min, max + 1);
        }

        /// <summary>True with the given probability (0 never, 1 always).</summary>
        public static bool Chance(this System.Random random, float probability)
        {
            return random.NextDouble() < probability;
        }
    }
}
