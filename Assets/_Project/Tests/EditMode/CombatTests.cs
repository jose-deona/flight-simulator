using FlightSimulator.Combat;
using NUnit.Framework;
using UnityEngine;

namespace FlightSimulator.Tests
{
    /// <summary>The parts of the combat that need no plane: the stock of missiles and flares, and the sides.</summary>
    public class CombatTests
    {
        [Test]
        public void AStockStartsFullAndRunsOut()
        {
            ReloadingStock stock = new ReloadingStock(2, 5f);

            Assert.That(stock.TryTake(), Is.True);
            Assert.That(stock.TryTake(), Is.True);
            Assert.That(stock.TryTake(), Is.False);
            Assert.That(stock.Count, Is.EqualTo(0));
        }

        [Test]
        public void AStockReloadsOneAtATimeAndNeverPastFull()
        {
            ReloadingStock stock = new ReloadingStock(2, 5f);
            stock.TryTake();
            stock.TryTake();

            stock.Tick(4f);
            Assert.That(stock.Count, Is.EqualTo(0));
            Assert.That(stock.ReloadProgress, Is.EqualTo(0.8f).Within(1e-4f));

            stock.Tick(1f);
            Assert.That(stock.Count, Is.EqualTo(1));

            stock.Tick(5f);
            stock.Tick(5f);
            Assert.That(stock.Count, Is.EqualTo(2));
            Assert.That(stock.ReloadProgress, Is.EqualTo(1f));
        }

        [Test]
        public void RefillingStartsTheReloadAgain()
        {
            ReloadingStock stock = new ReloadingStock(2, 5f);
            stock.TryTake();
            stock.Tick(4f);

            stock.Refill();
            stock.TryTake();
            stock.Tick(2f);

            Assert.That(stock.Count, Is.EqualTo(1), "the four seconds from before the refill must not count");
        }

        [Test]
        public void OnlyPlanesOfTheSameSideAreAllies()
        {
            Transform one = WithTeam(1);
            Transform wingman = WithTeam(1);
            Transform rival = WithTeam(2);
            Transform alone = new GameObject("No side").transform;
            Transform alsoAlone = new GameObject("No side either").transform;

            try
            {
                Assert.That(Team.AreAllies(one, wingman), Is.True);
                Assert.That(Team.AreAllies(one, rival), Is.False);
                Assert.That(Team.AreAllies(one, one), Is.False, "nobody is their own ally");
                Assert.That(Team.AreAllies(one, alone), Is.False);
                Assert.That(Team.AreAllies(alone, alsoAlone), Is.False);
                Assert.That(Team.AreAllies(one, null), Is.False);
            }
            finally
            {
                foreach (Transform plane in new[] { one, wingman, rival, alone, alsoAlone })
                {
                    Object.DestroyImmediate(plane.gameObject);
                }
            }
        }

        private static Transform WithTeam(int number)
        {
            GameObject plane = new GameObject("Side " + number);
            plane.AddComponent<Team>().Number = number;
            return plane.transform;
        }
    }
}
