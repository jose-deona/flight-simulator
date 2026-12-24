using System;

namespace FlightSimulator.Online
{
    /// <summary>
    /// An online game could not be created or joined. Its message is written for the player, ready to be
    /// shown on the menu; the technical reason is in the inner exception, for the console.
    /// </summary>
    public class OnlineException : Exception
    {
        public OnlineException(string message, Exception reason = null) : base(message, reason)
        {
        }
    }
}
