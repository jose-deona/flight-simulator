using System;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Game
{
    /// <summary>
    /// Marks a plane as one of the enemies the player has to shoot down to win the match.
    /// It only turns the plane's <see cref="PlaneCrash.Crashed"/> into <see cref="ShotDown"/>,
    /// so neither the crash code nor the pilot (trained agent or waypoint drone) knows about the match.
    /// </summary>
    [RequireComponent(typeof(PlaneCrash))]
    public class Enemy : MonoBehaviour
    {
        private PlaneCrash crash;

        /// <summary>Raised once, when the enemy is shot down or crashes on its own.</summary>
        public event Action<Enemy> ShotDown;

        public bool IsShotDown { get; private set; }

        private void Awake()
        {
            crash = GetComponent<PlaneCrash>();
        }

        private void OnEnable()
        {
            crash.Crashed += OnCrashed;
        }

        private void OnDisable()
        {
            crash.Crashed -= OnCrashed;
        }

        private void OnCrashed(PlaneCrash crashedPlane)
        {
            if (IsShotDown)
            {
                return;
            }

            IsShotDown = true;
            ShotDown?.Invoke(this);
        }
    }
}
