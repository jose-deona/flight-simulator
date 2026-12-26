using FlightSimulator.Combat;

namespace FlightSimulator.City
{
    /// <summary>
    /// Marks a piece of a collapsed building. Buildings ignore impacts from debris,
    /// so falling chunks do not knock down the buildings around them in a chain reaction.
    /// </summary>
    public class DebrisChunk : HarmlessBody
    {
    }
}
