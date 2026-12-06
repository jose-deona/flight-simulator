using System;
using FlightSimulator.City;
using FlightSimulator.Combat;
using UnityEngine;

namespace FlightSimulator.Game
{
    /// <summary>
    /// Score of the match: points for every enemy and every building the player brings down. Like
    /// <c>AgentRewards</c>, it credits a kill through the damage source (<see cref="Health.LastDamageSource"/>
    /// and <see cref="Building.LastDamageSource"/>), so enemies that crash on their own and buildings
    /// knocked down by another plane give nothing. Nothing is added once the result is decided.
    /// </summary>
    [RequireComponent(typeof(MatchManager))]
    public class ScoreKeeper : MonoBehaviour
    {
        [Tooltip("Points for each enemy the player shoots down.")]
        [SerializeField, Min(0)] private int enemyPoints = 100;

        [Tooltip("Points for each building the player's weapons bring down.")]
        [SerializeField, Min(0)] private int buildingPoints = 25;

        [Tooltip("City whose buildings count. Found in the scene when left empty.")]
        [SerializeField] private CityGenerator city;

        private MatchManager match;

        /// <summary>Raised when points are added, with the points just added.</summary>
        public event Action<ScoreKeeper, int> ScoreChanged;

        public int Score { get; private set; }

        /// <summary>Enemies shot down by the player (not the ones that crashed on their own).</summary>
        public int EnemiesShotDown { get; private set; }

        /// <summary>Buildings brought down by the player's weapons.</summary>
        public int BuildingsDestroyed { get; private set; }

        private void Awake()
        {
            match = GetComponent<MatchManager>();
            if (city == null)
            {
                city = FindAnyObjectByType<CityGenerator>();
            }
        }

        // The city builds itself in Awake, so its buildings are only there from Start on.
        private void Start()
        {
            match.EnemyShotDown += OnEnemyShotDown;

            if (city != null)
            {
                foreach (Building building in city.Buildings)
                {
                    building.Collapsed += OnBuildingCollapsed;
                }
            }
        }

        private void OnDestroy()
        {
            if (match != null)
            {
                match.EnemyShotDown -= OnEnemyShotDown;
            }

            if (city != null)
            {
                foreach (Building building in city.Buildings)
                {
                    if (building != null)
                    {
                        building.Collapsed -= OnBuildingCollapsed;
                    }
                }
            }
        }

        // MatchManager raises EnemyShotDown before deciding the result, so the last enemy still counts.
        private void OnEnemyShotDown(MatchManager endingMatch, Enemy enemy)
        {
            Health health = enemy.GetComponent<Health>();
            if (health != null && IsByPlayer(health.LastDamageSource))
            {
                EnemiesShotDown++;
                Add(enemyPoints);
            }
        }

        private void OnBuildingCollapsed(Building building)
        {
            if (IsByPlayer(building.LastDamageSource))
            {
                BuildingsDestroyed++;
                Add(buildingPoints);
            }
        }

        private bool IsByPlayer(GameObject source)
        {
            return source != null && match.Player != null && !match.IsDecided && source == match.Player.gameObject;
        }

        private void Add(int points)
        {
            Score += points;
            ScoreChanged?.Invoke(this, points);
        }
    }
}
