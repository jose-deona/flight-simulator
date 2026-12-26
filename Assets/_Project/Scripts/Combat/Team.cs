using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// The side a plane fights on. Weapons do no damage to, and the target lock skips, a plane of the
    /// same side. A plane without a Team has no allies, so everything can hurt it and lock on to it.
    /// </summary>
    [DisallowMultipleComponent]
    public class Team : MonoBehaviour
    {
        [Tooltip("Planes with the same number are allies.")]
        [SerializeField] private int number;

        /// <summary>Planes with the same number are allies.</summary>
        public int Number
        {
            get => number;
            set => number = value;
        }

        /// <summary>True for two different planes that are on the same side.</summary>
        public static bool AreAllies(Component one, Component other)
        {
            return one != null && other != null && one.gameObject != other.gameObject
                && one.TryGetComponent(out Team side) && other.TryGetComponent(out Team otherSide)
                && side.number == otherSide.number;
        }
    }
}
