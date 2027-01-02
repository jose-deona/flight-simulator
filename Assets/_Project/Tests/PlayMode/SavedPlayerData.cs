using System;
using System.Collections.Generic;
using FlightSimulator.Game;
using FlightSimulator.Settings;
using UnityEngine;

namespace FlightSimulator.Tests
{
    /// <summary>
    /// The settings and the best scores saved on this computer. The tests change them, so they are read
    /// before each test and put back after it: running the tests must not cost anyone their record.
    /// </summary>
    public sealed class SavedPlayerData
    {
        private readonly Dictionary<string, int?> scores = new Dictionary<string, int?>();
        private readonly float volume = GameSettings.Volume;
        private readonly bool vibration = GameSettings.Vibration;
        private readonly bool easyControls = GameSettings.EasyControls;
        private readonly bool invertPitch = GameSettings.InvertPitch;
        private readonly bool pauseOnFocusLoss = GameSettings.PauseOnFocusLoss;
        private readonly bool virtualReality = GameSettings.VirtualReality;
        private readonly GraphicsQuality graphicsQuality = GameSettings.GraphicsQuality;
        private readonly Difficulty difficulty = GameSettings.Difficulty;
        private readonly GameMode gameMode = GameSettings.GameMode;

        public SavedPlayerData()
        {
            foreach (Difficulty level in Enum.GetValues(typeof(Difficulty)))
            {
                foreach (GameMode mode in Enum.GetValues(typeof(GameMode)))
                {
                    string key = ScoreManager.HighScoreKeyFor(level, mode);
                    scores[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : null;
                }
            }

            string landing = LandingJudge.BestLandingKey;
            scores[landing] = PlayerPrefs.HasKey(landing) ? PlayerPrefs.GetInt(landing) : null;
        }

        public void Restore()
        {
            GameSettings.Volume = volume;
            GameSettings.Vibration = vibration;
            GameSettings.EasyControls = easyControls;
            GameSettings.InvertPitch = invertPitch;
            GameSettings.PauseOnFocusLoss = pauseOnFocusLoss;
            GameSettings.VirtualReality = virtualReality;
            GameSettings.GraphicsQuality = graphicsQuality;
            GameSettings.Difficulty = difficulty;
            GameSettings.GameMode = gameMode;

            foreach (KeyValuePair<string, int?> score in scores)
            {
                if (score.Value.HasValue)
                {
                    PlayerPrefs.SetInt(score.Key, score.Value.Value);
                }
                else
                {
                    PlayerPrefs.DeleteKey(score.Key);
                }
            }

            PlayerPrefs.Save();
        }
    }
}
