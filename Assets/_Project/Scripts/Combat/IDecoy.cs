using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Something that can draw a homing missile away from its target, such as a flare. Missiles
    /// look through <see cref="Decoys.Active"/> and may switch to a decoy in front of them, so
    /// they do not depend on what kind of decoy it is.
    /// </summary>
    public interface IDecoy
    {
        /// <summary>What a decoyed missile chases instead of its target.</summary>
        Transform Lure { get; }

        /// <summary>False once it can no longer draw missiles (a flare that has burnt out).</summary>
        bool IsActive { get; }
    }
}
