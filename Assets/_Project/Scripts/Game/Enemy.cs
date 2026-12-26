using System;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Game
{
    /// <summary>
    /// Marks a plane as one of the enemies the player has to shoot down to win the match.
    /// With spare lives (<see cref="PlaneLives"/>) it has to go down once for each.
    /// It only turns the plane's <see cref="PlaneCrash.Crashed"/> into <see cref="ShotDown"/>,
    /// so neither the crash code nor the pilot (trained agent or waypoint drone) knows about the match.
    /// </summary>
    [RequireComponent(typeof(PlaneCrash))]
    public class Enemy : MonoBehaviour
    {
        private PlaneCrash crash;

        /// <summary>Raised every time the enemy is shot down or crashes on its own: once for each of its <see cref="Lives"/>.</summary>
        public event Action<Enemy> ShotDown;

        /// <summary>Times it has to go down. 1 for a plane that does not come back.</summary>
        public int Lives => TryGetComponent(out PlaneLives lives) ? lives.StartingLives : 1;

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
            ShotDown?.Invoke(this);
        }
    }
}
