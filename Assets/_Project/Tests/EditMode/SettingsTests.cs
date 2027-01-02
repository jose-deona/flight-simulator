using System.Linq;
using FlightSimulator.Game;
using FlightSimulator.Settings;
using NUnit.Framework;

namespace FlightSimulator.Tests
{
    /// <summary>The names a player can have, the world of a match and where each best score is kept.</summary>
    public class SettingsTests
    {
        [TearDown]
        public void TearDown()
        {
            MatchWorld.Seed = null;
        }

        [TestCase("maverick", "MAVERICK")]
        [TestCase("  top gun  ", "TOP GUN")]
        [TestCase("peña", "PEÑA")]
        [TestCase("<b>ace</b>", "BACEB")]
        [TestCase("abcdefghijklmn", "ABCDEFGHIJ")]
        [TestCase("abcdefghi jk", "ABCDEFGHI")]
        [TestCase("???", "")]
        [TestCase(null, "")]
        public void NicknamesAreCleaned(string written, string expected)
        {
            Assert.That(Nickname.Clean(written), Is.EqualTo(expected));
        }

        [Test]
        public void WithoutASeedEachPartOfTheWorldPicksItsOwn()
        {
            MatchWorld.Seed = null;

            Assert.That(MatchWorld.SeedFor(WorldPart.City), Is.Null);
        }

        [Test]
        public void ASeedGivesEveryPartOfTheWorldADifferentOne()
        {
            MatchWorld.Seed = int.MaxValue;
            int?[] seeds = { MatchWorld.SeedFor(WorldPart.City), MatchWorld.SeedFor(WorldPart.Clouds), MatchWorld.SeedFor(WorldPart.TimeOfDay) };

            Assert.That(seeds[0], Is.EqualTo(int.MaxValue));
            Assert.That(seeds, Is.Unique);
        }

        [Test]
        public void EveryDifficultyOfEveryModeHasItsOwnBestScore()
        {
            string[] keys = (from Difficulty difficulty in System.Enum.GetValues(typeof(Difficulty))
                             from GameMode mode in System.Enum.GetValues(typeof(GameMode))
                             select ScoreManager.HighScoreKeyFor(difficulty, mode)).ToArray();

            Assert.That(keys, Has.Length.EqualTo(12));
            Assert.That(keys, Is.Unique);
            Assert.That(ScoreManager.HighScoreKeyFor(Difficulty.Normal), Is.EqualTo("FlightSimulator.HighScore"), "the best scores already saved are under this name");
        }
    }
}
