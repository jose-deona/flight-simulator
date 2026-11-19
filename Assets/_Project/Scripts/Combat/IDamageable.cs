using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Anything that can be damaged: planes, buildings and whatever comes later.
    /// Weapons and crashes look for this interface on what they hit and call
    /// <see cref="TakeDamage"/>, so they never need to know what kind of object it is.
    /// Each implementation decides what the damage means for it (lose health, collapse...).
    /// </summary>
    public interface IDamageable
    {
        /// <param name="amount">Damage points. Zero or negative amounts are ignored.</param>
        /// <param name="point">World point where the damage was dealt (hit point or blast centre).</param>
        /// <param name="source">What caused it (the plane that fired, a missile...), or null if unknown.</param>
        void TakeDamage(float amount, Vector3 point, GameObject source);
    }
}
