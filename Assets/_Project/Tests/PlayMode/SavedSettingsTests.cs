using FlightSimulator.Settings;
using NUnit.Framework;

namespace FlightSimulator.Tests
{
    /// <summary>What the player chooses in the Options. Their own choices are put back after each test.</summary>
    public class SavedSettingsTests
    {
        private SavedPlayerData saved;

        [SetUp]
        public void SetUp()
        {
            saved = new SavedPlayerData();
        }

        [TearDown]
        public void TearDown()
        {
            saved.Restore();
        }

        [Test]
        public void TheGameStartsWithoutAids()
        {
            GameSettings.EasyControls = true;
            GameSettings.VirtualReality = true;
            GameSettings.GraphicsQuality = GraphicsQuality.Low;
            GameSettings.Difficulty = Difficulty.Hard;
            GameSettings.GameMode = GameMode.Teams;

            GameSettings.ResetToDefaults();

            Assert.That(GameSettings.EasyControls, Is.False);
            Assert.That(GameSettings.VirtualReality, Is.False);
            Assert.That(GameSettings.GraphicsQuality, Is.EqualTo(GraphicsQuality.High));
            Assert.That(GameSettings.Difficulty, Is.EqualTo(Difficulty.Normal));
            Assert.That(GameSettings.GameMode, Is.EqualTo(GameMode.Mission));
        }

        [Test]
        public void ChangingASettingTellsWhoeverListens()
        {
            int times = 0;
            void Count() => times++;

            GameSettings.Changed += Count;
            GameSettings.InvertPitch = !GameSettings.InvertPitch;
            GameSettings.Changed -= Count;

            Assert.That(times, Is.EqualTo(1));
        }

        [Test]
        public void TheVolumeStaysBetweenNothingAndFull()
        {
            GameSettings.Volume = 3f;
            Assert.That(GameSettings.Volume, Is.EqualTo(1f));

            GameSettings.Volume = -1f;
            Assert.That(GameSettings.Volume, Is.EqualTo(0f));
        }
    }
}
