using System.Collections;
using System.Collections.Generic;
using FlightSimulator.Combat;
using FlightSimulator.Flight;
using FlightSimulator.Game;
using FlightSimulator.Settings;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FlightSimulator.Tests
{
    /// <summary>The rules: lives, how a match is won and lost, the pause and the score.</summary>
    public class MatchTests : PlayModeTest
    {
        private PlayerLives player;
        private MatchManager match;
        private ScoreManager score;
        private readonly List<Enemy> enemies = new List<Enemy>();

        [UnityTest]
        public IEnumerator BringingDownTheLastEnemyWins()
        {
            yield return StartMatch(2);
            Assert.That(match.EnemyCount, Is.EqualTo(2));

            Destroy(enemies[0]);
            Assert.That(match.EnemiesLeft, Is.EqualTo(1));
            Assert.That(match.IsDecided, Is.False);

            Destroy(enemies[1]);
            Assert.That(match.Result, Is.EqualTo(MatchResult.Victory));
        }

        [UnityTest]
        public IEnumerator AnEnemyWithSpareLivesHasToGoDownOnceForEach()
        {
            yield return StartMatch(1, enemyLives: 2);
            Assert.That(match.EnemyCount, Is.EqualTo(2));

            Destroy(enemies[0]);
            Assert.That(match.IsDecided, Is.False);

            // It comes back, protected for a moment.
            yield return Seconds(8f);
            Destroy(enemies[0]);
            Assert.That(match.Result, Is.EqualTo(MatchResult.Victory));
        }

        [UnityTest]
        public IEnumerator EveryCrashCostsALifeAndThePlaneComesBackWhereItStarted()
        {
            yield return StartMatch(1);
            Vector3 start = player.transform.position;
            Health health = player.GetComponent<Health>();
            yield return Seconds(2f);

            Crash(player);
            Assert.That(player.Lives, Is.EqualTo(2));
            Assert.That(player.IsWaitingToRespawn, Is.True);

            yield return Seconds(3.1f);
            Assert.That(player.IsWaitingToRespawn, Is.False);
            Assert.That(player.GetComponent<PlaneController>().enabled, Is.True);
            Assert.That(Vector3.Distance(player.transform.position, start), Is.LessThan(50f));
            Assert.That(health.Fraction, Is.EqualTo(1f));
            Assert.That(health.IsInvulnerable, Is.True, "nobody is shot down on arrival");

            yield return Seconds(3.1f);
            Assert.That(health.IsInvulnerable, Is.False);
            Assert.That(match.IsDecided, Is.False);
        }

        [UnityTest]
        public IEnumerator RunningOutOfLivesLoses()
        {
            yield return StartMatch(1);
            player.StartWith(1);

            Crash(player);

            Assert.That(match.Result, Is.EqualTo(MatchResult.GameOver));
            Assert.That(player.IsWaitingToRespawn, Is.False);
            Assert.That(score.VictoryBonus, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator TheFirstResultIsTheOneThatCounts()
        {
            yield return StartMatch(1);
            player.StartWith(1);
            int decided = 0;
            match.Decided += _ => decided++;

            Destroy(enemies[0]);
            Crash(player);

            Assert.That(match.Result, Is.EqualTo(MatchResult.Victory));
            Assert.That(decided, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator TheEndScreenWaitsForTheLastExplosionAndThenTimeStops()
        {
            yield return StartMatch(1);
            Destroy(enemies[0]);

            yield return Seconds(1f);
            Assert.That(match.HasEnded, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            yield return Seconds(2f);
            Assert.That(match.HasEnded, Is.True);
            Assert.That(match.CanPause, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
        }

        [UnityTest]
        public IEnumerator ThePauseStopsTimeAndLetsGoOfTheControls()
        {
            yield return StartMatch(1);
            PlayerPlaneInput controls = player.GetComponent<PlayerPlaneInput>();
            controls.enabled = true;

            match.Pause();
            Vector3 position = player.transform.position;
            yield return Seconds(1f);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(controls.enabled, Is.False);
            Assert.That(player.transform.position, Is.EqualTo(position));

            match.Resume();
            yield return Seconds(1f);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(controls.enabled, Is.True);
            Assert.That(player.transform.position, Is.Not.EqualTo(position));
        }

        [UnityTest]
        public IEnumerator ASharedMatchGoesOnForTheOthers()
        {
            yield return StartMatch(0, shared: true);
            player.StartWith(1);

            match.Pause();
            Assert.That(match.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "the time belongs to everyone");
            Assert.That(match.CanRetry, Is.False);

            Crash(player);
            Assert.That(match.IsDecided, Is.False, "the others may still be flying");

            match.EndShared(MatchResult.GameOver, "ANA WINS");
            match.EndShared(MatchResult.Victory, "TOO LATE");
            Assert.That(match.Result, Is.EqualTo(MatchResult.GameOver));
            Assert.That(match.SharedResult, Is.EqualTo("ANA WINS"));
        }

        [UnityTest]
        public IEnumerator OnlyWhatThePlayerBringsDownGivesPoints()
        {
            yield return StartMatch(3);

            Destroy(enemies[0]);
            Assert.That((score.Score, score.EnemiesShotDown), Is.EqualTo((100, 1)));

            // This one crashes by itself.
            enemies[1].GetComponent<PlaneCrash>().Crash();
            Assert.That((score.Score, score.EnemiesShotDown), Is.EqualTo((100, 1)));
            Assert.That(match.EnemiesLeft, Is.EqualTo(1), "but it is down all the same");
        }

        [UnityTest]
        public IEnumerator AVictoryAddsABonusForTheLivesAndTheTime()
        {
            yield return StartMatch(1);
            Crash(player);
            yield return Seconds(4f);

            Destroy(enemies[0]);

            int seconds = Mathf.FloorToInt(300f - match.MatchTime);
            Assert.That(score.VictoryBonus, Is.EqualTo(2 * 200 + seconds * 2));
            Assert.That(score.Score, Is.EqualTo(100 + score.VictoryBonus));
        }

        [UnityTest]
        public IEnumerator EachDifficultyKeepsItsOwnBestScore()
        {
            GameSettings.Difficulty = Difficulty.Hard;
            PlayerPrefs.SetInt(ScoreManager.HighScoreKeyFor(Difficulty.Normal), 7);
            PlayerPrefs.SetInt(ScoreManager.HighScoreKeyFor(Difficulty.Hard), 5);
            yield return StartMatch(1);
            Assert.That(score.HighScore, Is.EqualTo(5));

            Destroy(enemies[0]);

            Assert.That(score.IsNewHighScore, Is.True);
            Assert.That(PlayerPrefs.GetInt(ScoreManager.HighScoreKeyFor(Difficulty.Hard)), Is.EqualTo(score.Score));
            Assert.That(PlayerPrefs.GetInt(ScoreManager.HighScoreKeyFor(Difficulty.Normal)), Is.EqualTo(7));
        }

        [UnityTest]
        public IEnumerator AWorseScoreDoesNotReplaceTheBest()
        {
            string key = ScoreManager.HighScoreKeyFor(Difficulty.Normal);
            PlayerPrefs.SetInt(key, 1000000);
            yield return StartMatch(1);

            Destroy(enemies[0]);

            Assert.That(score.IsNewHighScore, Is.False);
            Assert.That(PlayerPrefs.GetInt(key), Is.EqualTo(1000000));
        }

        /// <summary>The smallest match there can be: the player, some enemies far from each other and the rules.</summary>
        private IEnumerator StartMatch(int enemyCount, int enemyLives = 1, bool shared = false)
        {
            player = SpawnPlane(new Vector3(0f, 2000f, 0f), 200f, AddLives<PlayerLives>).GetComponent<PlayerLives>();

            enemies.Clear();
            for (int i = 0; i < enemyCount; i++)
            {
                Vector3 position = new Vector3(3000f * (i + 1), 2000f, 0f);
                PlaneController plane = SpawnPlane(position, 200f, enemy =>
                {
                    enemy.AddComponent<Enemy>();
                    if (enemyLives > 1)
                    {
                        AddLives<PlaneLives>(enemy);
                    }
                });

                if (plane.TryGetComponent(out PlaneLives lives))
                {
                    lives.StartWith(enemyLives);
                }

                enemies.Add(plane.GetComponent<Enemy>());
            }

            GameObject rules = new GameObject("Match");
            rules.SetActive(false);
            match = rules.AddComponent<MatchManager>();
            match.IsShared = shared;
            score = rules.AddComponent<ScoreManager>();
            rules.SetActive(true);
            yield return null;
        }

        private static void AddLives<T>(GameObject plane) where T : PlaneLives
        {
            plane.AddComponent<AirStart>();
            plane.AddComponent<PlaneRespawn>();
            plane.AddComponent<T>();
        }

        /// <summary>The player shoots an enemy down.</summary>
        private void Destroy(Enemy enemy)
        {
            enemy.GetComponent<Health>().TakeDamage(1000f, enemy.transform.position, player.gameObject);
        }

        private static void Crash(PlaneLives plane)
        {
            plane.GetComponent<PlaneCrash>().Crash();
        }
    }
}
