using Unity.Netcode;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// The time shared by all the players of an online game: the host's clock, which everyone else
    /// works out from how long messages take to come and go. Each state of a plane carries this time,
    /// so whoever receives it knows how old it is.
    /// </summary>
    public static class OnlineClock
    {
        /// <summary>Shared time minus the game's own time on this computer.</summary>
        private static double offset;

        /// <summary>Shared time of this frame. It goes on while the game's own time is stopped.</summary>
        public static double Now { get; private set; }

        /// <summary>
        /// Shared time of the physics step that is running. Physics advances in fixed steps that do not
        /// match the frames, and at 300 m/s half a step is already 3 m, so the planes are sent and drawn
        /// with the time of the step and not with that of the frame.
        /// </summary>
        public static double PhysicsTime => Time.fixedTimeAsDouble + offset;

        /// <summary>Reads the network's clock. Call it once per frame.</summary>
        public static void Tick(NetworkManager network)
        {
            // On the others, the network's local time runs ahead of the host by a buffer, so that what they
            // send arrives in time. Without it, it is the host's time now.
            Now = network.IsServer
                ? network.ServerTime.Time
                : network.LocalTime.Time - network.NetworkTimeSystem.LocalBufferSec;
            offset = Now - Time.timeAsDouble;
        }
    }
}
