using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Something that knows what a weapon should aim at, such as the target lock of
    /// Target lock and combat HUD (#35). Launchers ask it for the target when they fire,
    /// so they do not depend on how the target was chosen.
    /// </summary>
    public interface ITargetProvider
    {
        /// <summary>Current target, or null when nothing is locked.</summary>
        Transform CurrentTarget { get; }
    }
}
