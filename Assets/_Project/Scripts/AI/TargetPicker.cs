using FlightSimulator.Combat;
using UnityEngine;

namespace FlightSimulator.AI
{
    /// <summary>
    /// Chooses who a <see cref="PlaneAgent"/> fights when there is more than one rival. The brain only
    /// knows how to fight one plane at a time, so this looks at every living plane that is not an ally
    /// (<see cref="Team"/>) and gives it the best one: the closest, better still if it is aiming at us,
    /// and worse if an ally is already after it, so a team spreads out.
    ///
    /// It thinks again every second or so, and at once when the target goes down, and only changes
    /// to a clearly better one, so the agent does not hesitate between two at the same distance.
    /// </summary>
    [RequireComponent(typeof(PlaneAgent), typeof(Health))]
    public class TargetPicker : MonoBehaviour
    {
        [Tooltip("Seconds between two looks around.")]
        [SerializeField, Min(0.1f)] private float interval = 1f;

        [Tooltip("How much closer a rival that is aiming at us seems: 0.6 makes 1000 m count as 600.")]
        [SerializeField, Range(0.1f, 1f)] private float attackerFactor = 0.6f;

        [Tooltip("How much farther a rival seems for each ally already after it: 0.5 makes 1000 m count as 1500.")]
        [SerializeField, Min(0f)] private float takenPenalty = 0.5f;

        [Tooltip("A new rival has to be this much better than the current one to change to it.")]
        [SerializeField, Range(0.1f, 1f)] private float changeBelow = 0.7f;

        private PlaneAgent agent;
        private Health ownHealth;
        private Health current;
        private float nextLook;

        private void Awake()
        {
            agent = GetComponent<PlaneAgent>();
            ownHealth = GetComponent<Health>();

            // Not all of them on the same frame.
            nextLook = Time.time + Random.value * interval;
        }

        // Before the agent takes its first decision.
        private void Start()
        {
            Look();
        }

        private void Update()
        {
            if (ownHealth.IsDead)
            {
                return;
            }

            if (Time.time >= nextLook || !IsRival(current))
            {
                Look();
            }
        }

        private void Look()
        {
            nextLook = Time.time + interval;

            Health best = null;
            float bestCost = float.MaxValue;
            foreach (Health other in Health.Active)
            {
                if (!IsRival(other))
                {
                    continue;
                }

                float cost = Cost(other);
                if (cost < bestCost)
                {
                    best = other;
                    bestCost = cost;
                }
            }

            if (IsRival(current) && bestCost > Cost(current) * changeBelow)
            {
                best = current;
            }

            current = best;
            agent.Target = best != null ? best.transform : null;
        }

        private bool IsRival(Health other)
        {
            return other != null && other != ownHealth && other.isActiveAndEnabled && !other.IsDead && !Team.AreAllies(ownHealth, other);
        }

        /// <summary>How bad a target is: its distance, changed by who it aims at and who is after it.</summary>
        private float Cost(Health rival)
        {
            float cost = Vector3.Distance(transform.position, rival.transform.position);
            if (rival.TryGetComponent(out TargetLock aim) && aim.Candidate == ownHealth)
            {
                cost *= attackerFactor;
            }

            int taken = 0;
            foreach (Health other in Health.Active)
            {
                if (!other.IsDead && Team.AreAllies(ownHealth, other)
                    && other.TryGetComponent(out PlaneAgent ally) && ally.Target == rival.transform)
                {
                    taken++;
                }
            }

            return cost * (1f + takenPenalty * taken);
        }
    }
}
