using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Every decoy in the air, so a missile can check what could lure it without searching the
    /// scene. Decoys add themselves when they appear and remove themselves when they go.
    /// </summary>
    public static class Decoys
    {
        private static readonly List<IDecoy> active = new List<IDecoy>();

        public static IReadOnlyList<IDecoy> Active => active;

        public static void Add(IDecoy decoy)
        {
            if (!active.Contains(decoy))
            {
                active.Add(decoy);
            }
        }

        public static void Remove(IDecoy decoy)
        {
            active.Remove(decoy);
        }

        /// <summary>The decoy closest to a point, or null when there is none in the air.</summary>
        public static IDecoy Closest(Vector3 point)
        {
            IDecoy closest = null;
            float shortest = float.PositiveInfinity;
            foreach (IDecoy decoy in active)
            {
                float distance = (decoy.Lure.position - point).sqrMagnitude;
                if (distance < shortest)
                {
                    closest = decoy;
                    shortest = distance;
                }
            }

            return closest;
        }

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            active.Clear();
        }
    }
}
