using System;
using FlightSimulator.City;
using FlightSimulator.Combat;
using FlightSimulator.Settings;
using UnityEngine;

namespace FlightSimulator.Game
{
    /// <summary>
    /// Score of the match and the best score so far. During the match it adds points for every enemy
    /// and every building the player brings down; like <c>AgentRewards</c>, a kill is credited through
    /// the damage source (<see cref="Health.LastDamageSource"/> and <see cref="Building.LastDamageSource"/>),
    /// so enemies that crash on their own and buildings knocked down by another plane give nothing.
    ///
    /// When the result is decided a victory adds a bonus for every life left and for finishing fast,
    /// and the score is saved as the new best if it beats it (<see cref="PlayerPrefs"/>). Each
    /// difficulty of each mode keeps its own best score.
    /// </summary>
    [RequireComponent(typeof(MatchManager))]
    public class ScoreManager : MonoBehaviour
    {
        // Normal keeps the key from before there were difficulties, so its best score is not lost.
        private const string HighScoreKey = "FlightSimulator.HighScore";

        [Header("Kills")]
        [Tooltip("Points for each enemy the player shoots down.")]
        [SerializeField, Min(0)] private int enemyPoints = 100;

        [Tooltip("Points for each building the player's weapons bring down.")]
        [SerializeField, Min(0)] private int buildingPoints = 25;

        [Header("Victory bonus")]
        [Tooltip("Points for each life left when the match is won.")]
        [SerializeField, Min(0)] private int pointsPerLifeLeft = 200;

        [Tooltip("Seconds within which a victory earns a time bonus; the faster, the bigger.")]
        [SerializeField, Min(1f)] private float parTime = 300f;

        [Tooltip("Points for each second under the par time when the match is won.")]
        [SerializeField, Min(0)] private int pointsPerSecondUnderPar = 2;

        [Tooltip("City whose buildings count. Found in the scene when left empty.")]
        [SerializeField] private CityGenerator city;

        private MatchManager match;

        /// <summary>Raised when points are added, with the points just added.</summary>
        public event Action<ScoreManager, int> ScoreChanged;

        public int Score { get; private set; }

        /// <summary>Best score saved on this computer, including this match once it is over.</summary>
        public int HighScore { get; private set; }

        /// <summary>True once the match is over and this score beat the previous best.</summary>
        public bool IsNewHighScore { get; private set; }

        /// <summary>Enemies shot down by the player (not the ones that crashed on their own).</summary>
        public int EnemiesShotDown { get; private set; }

        /// <summary>Buildings brought down by the player's weapons.</summary>
        public int BuildingsDestroyed { get; private set; }

        /// <summary>Points from the lives left and the time, added when the match is won. 0 otherwise.</summary>
        public int VictoryBonus { get; private set; }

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
            // The match reads its difficulty and mode in Awake, so they are known from here on.
            HighScore = PlayerPrefs.GetInt(HighScoreKeyFor(match.Difficulty, match.Mode), 0);
            match.EnemyShotDown += OnEnemyShotDown;
            match.Decided += OnMatchDecided;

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
                match.Decided -= OnMatchDecided;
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

        /// <summary>The PlayerPrefs key of the best score at one difficulty of one mode. The mission has the keys from before there were modes.</summary>
        public static string HighScoreKeyFor(Difficulty difficulty, GameMode mode = GameMode.Mission)
        {
            string key = mode == GameMode.Mission ? HighScoreKey : $"{HighScoreKey}.{mode}";
            return difficulty == Difficulty.Normal ? key : $"{key}.{difficulty}";
        }

        /// <summary>Saves the score as the best one if it beats it. Called when the match is decided.</summary>
        public void Save()
        {
            if (Score <= HighScore)
            {
                return;
            }

            HighScore = Score;
            IsNewHighScore = true;
            PlayerPrefs.SetInt(HighScoreKeyFor(match.Difficulty, match.Mode), HighScore);
            PlayerPrefs.Save();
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

        private void OnMatchDecided(MatchManager decidedMatch)
        {
            if (decidedMatch.Result == MatchResult.Victory)
            {
                int livesLeft = decidedMatch.Player != null ? decidedMatch.Player.Lives : 0;
                int secondsUnderPar = Mathf.Max(0, Mathf.FloorToInt(parTime - decidedMatch.MatchTime));
                VictoryBonus = livesLeft * pointsPerLifeLeft + secondsUnderPar * pointsPerSecondUnderPar;
                Add(VictoryBonus);
            }

            Save();
        }

        private bool IsByPlayer(GameObject source)
        {
            return source != null && match.Player != null && !match.IsDecided && source == match.Player.gameObject;
        }

        private void Add(int points)
        {
            if (points <= 0)
            {
                return;
            }

            Score += points;
            ScoreChanged?.Invoke(this, points);
        }
    }
}
