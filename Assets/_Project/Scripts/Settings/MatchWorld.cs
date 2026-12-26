using UnityEngine;

namespace FlightSimulator.Settings
{
    /// <summary>The parts of the world that are different every match.</summary>
    public enum WorldPart
    {
        City,
        Clouds,
        TimeOfDay,
    }

    /// <summary>
    /// The world the next match is flown in, for whoever needs a certain one: with the same
    /// <see cref="Seed"/> the city, the clouds and the time of day are the same on every computer.
    /// Without a seed, which is the normal case, each part of the world picks its own as always.
    /// Set it before the match scene loads.
    /// </summary>
    public static class MatchWorld
    {
        /// <summary>Seed of the whole world, or null to let each part pick its own.</summary>
        public static int? Seed { get; set; }

        /// <summary>Seed for one part of the world, or null when no world has been picked. The city uses the seed as it is.</summary>
        public static int? SeedFor(WorldPart part)
        {
            return Seed.HasValue ? unchecked(Seed.Value + (int)part * 7919) : null;
        }

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Seed = null;
        }
    }
}
