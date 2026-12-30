using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FlightSimulator.City;
using FlightSimulator.Game;
using FlightSimulator.Settings;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FlightSimulator.Tests
{
    /// <summary>The real scenes of the game. An error in the console while they run also fails the test.</summary>
    public class SceneTests : PlayModeTest
    {
        [UnityTest]
        public IEnumerator TheMainMenuOpens()
        {
            yield return Open("MainMenu");
            yield return Seconds(1f);
        }

        [UnityTest]
        public IEnumerator TheMissionStartsReadyToPlay()
        {
            yield return Open("CityScene");
            MatchManager match = Object.FindAnyObjectByType<MatchManager>();
            Assert.That(match, Is.Not.Null);
            Assert.That(match.Player, Is.Not.Null);
            Assert.That(match.Player.Lives, Is.EqualTo(3));
            Assert.That(match.EnemyCount, Is.GreaterThan(0));
            Assert.That(match.CanGoToMainMenu, Is.True);

            yield return Seconds(3f);
            Assert.That(match.IsDecided, Is.False);
            Assert.That(match.Player.Lives, Is.EqualTo(3), "nobody crashes as soon as the match starts");
        }

        [UnityTest]
        public IEnumerator TheSameSeedBuildsTheSameCity()
        {
            List<string> first = new List<string>();
            List<string> again = new List<string>();
            List<string> other = new List<string>();
            yield return BuildCity(7, first);
            yield return BuildCity(7, again);
            yield return BuildCity(8, other);

            Assert.That(first, Has.Count.GreaterThan(100));
            Assert.That(again, Is.EqualTo(first));
            Assert.That(other, Is.Not.EqualTo(first));
        }

        [UnityTest]
        public IEnumerator OnlyBuildingsThePlayerBringsDownGivePoints()
        {
            yield return Open("CityScene");
            ScoreManager score = Object.FindAnyObjectByType<ScoreManager>();
            GameObject player = Object.FindAnyObjectByType<PlayerLives>().gameObject;
            IReadOnlyList<Building> buildings = Object.FindAnyObjectByType<CityGenerator>().Buildings;

            Building building = buildings[0];
            building.TakeDamage(0.5f * building.StructuralHealth, building.transform.position, player);
            Assert.That(building.IsCollapsed, Is.False);
            building.TakeDamage(0.6f * building.StructuralHealth, building.transform.position, player);
            Assert.That(building.IsCollapsed, Is.True);
            Assert.That((score.Score, score.BuildingsDestroyed), Is.EqualTo((25, 1)));

            buildings[1].TakeDamage(2f * buildings[1].StructuralHealth, buildings[1].transform.position, null);
            Assert.That(buildings[1].IsCollapsed, Is.True);
            Assert.That((score.Score, score.BuildingsDestroyed), Is.EqualTo((25, 1)));
        }

        /// <summary>Writes down every building of the city of a seed: where it is, how big and of which kind.</summary>
        private static IEnumerator BuildCity(int seed, List<string> result)
        {
            MatchWorld.Seed = seed;
            yield return Open("CityScene");
            CityGenerator city = Object.FindAnyObjectByType<CityGenerator>();
            Assert.That(city.Seed, Is.EqualTo(seed));
            result.AddRange(city.Buildings.Select(b => $"{b.Template.name} {b.transform.position:F2} {b.Size:F2}"));
        }
    }
}
