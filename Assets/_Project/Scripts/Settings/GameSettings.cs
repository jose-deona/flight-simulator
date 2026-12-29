using System;
using UnityEngine;

namespace FlightSimulator.Settings
{
    /// <summary>
    /// The player's settings, changed from the Options screen and kept between sessions in
    /// PlayerPrefs. A static class with no other game code under it, so any module can read it:
    /// the player's input reads <see cref="EasyControls"/> and <see cref="InvertPitch"/>, the controller feedback
    /// <see cref="Vibration"/>, the match <see cref="PauseOnFocusLoss"/> and <see cref="Difficulty"/>, and the volume is set here
    /// on the AudioListener. <see cref="GraphicsDetail"/> applies the <see cref="GraphicsQuality"/>. Every change applies at once and raises <see cref="Changed"/>.
    /// </summary>
    public static class GameSettings
    {
        private const string VolumeKey = "settings.volume";
        private const string VibrationKey = "settings.vibration";
        private const string EasyControlsKey = "settings.easyControls";
        private const string InvertPitchKey = "settings.invertPitch";
        private const string PauseOnFocusLossKey = "settings.pauseOnFocusLoss";
        private const string DifficultyKey = "settings.difficulty";
        private const string GameModeKey = "settings.gameMode";
        private const string VirtualRealityKey = "settings.virtualReality";
        private const string GraphicsQualityKey = "settings.graphicsQuality";
        private const string NicknameKey = "settings.nickname";

        /// <summary>Raised after any setting changes.</summary>
        public static event Action Changed;

        /// <summary>Master volume, from 0 to 1, set on the AudioListener.</summary>
        public static float Volume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
            set
            {
                PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
                AudioListener.volume = Volume;
                Changed?.Invoke();
            }
        }

        /// <summary>Controller rumble and adaptive triggers. The lightbar keeps working when it is off.</summary>
        public static bool Vibration
        {
            get => GetBool(VibrationKey, true);
            set => SetBool(VibrationKey, value);
        }

        /// <summary>
        /// On: the player points and the plane flies there. Off: the stick moves the plane, as in a real one.
        /// Off until the player asks for the help.
        /// </summary>
        public static bool EasyControls
        {
            get => GetBool(EasyControlsKey, false);
            set => SetBool(EasyControlsKey, value);
        }

        /// <summary>
        /// Off: push the stick (or W) forward to lower the nose, like a real plane. On: forward raises it.
        /// With the <see cref="EasyControls"/> forward points up, and this turns it over too.
        /// </summary>
        public static bool InvertPitch
        {
            get => GetBool(InvertPitchKey, false);
            set => SetBool(InvertPitchKey, value);
        }

        /// <summary>Pause the match when the game window loses focus (an Alt+Tab, say).</summary>
        public static bool PauseOnFocusLoss
        {
            get => GetBool(PauseOnFocusLossKey, true);
            set => SetBool(PauseOnFocusLossKey, value);
        }

        /// <summary>
        /// Play in a VR headset when there is one. The main menu follows it at once, and a match reads it
        /// when it starts, like the <see cref="Difficulty"/>.
        /// </summary>
        public static bool VirtualReality
        {
            get => GetBool(VirtualRealityKey, false);
            set => SetBool(VirtualRealityKey, value);
        }

        /// <summary>
        /// How good the enemy pilots are. A match reads it when it starts, so a change made from the
        /// pause menu counts from the next mission.
        /// </summary>
        public static Difficulty Difficulty
        {
            get => (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, (int)Difficulty.Normal), (int)Difficulty.Easy, (int)Difficulty.Hard);
            set
            {
                PlayerPrefs.SetInt(DifficultyKey, (int)value);
                Changed?.Invoke();
            }
        }

        /// <summary>How much detail the game is drawn with. A change applies at once, also in a paused match.</summary>
        public static GraphicsQuality GraphicsQuality
        {
            get => (GraphicsQuality)Mathf.Clamp(PlayerPrefs.GetInt(GraphicsQualityKey, (int)GraphicsQuality.High), (int)GraphicsQuality.Low, (int)GraphicsQuality.High);
            set
            {
                PlayerPrefs.SetInt(GraphicsQualityKey, (int)value);
                Changed?.Invoke();
            }
        }

        /// <summary>Who fights whom. Chosen in the main menu and read by a match when it starts.</summary>
        public static GameMode GameMode
        {
            get => (GameMode)Mathf.Clamp(PlayerPrefs.GetInt(GameModeKey, (int)GameMode.Mission), (int)GameMode.Mission, (int)GameMode.FreeForAll);
            set
            {
                PlayerPrefs.SetInt(GameModeKey, (int)value);
                Changed?.Invoke();
            }
        }

        /// <summary>
        /// The name the others see online, or empty when the player has not picked one. It is asked for
        /// when going online and not in the Options, so <see cref="ResetToDefaults"/> leaves it alone.
        /// </summary>
        public static string Nickname
        {
            get => Settings.Nickname.Clean(PlayerPrefs.GetString(NicknameKey, ""));
            set
            {
                PlayerPrefs.SetString(NicknameKey, Settings.Nickname.Clean(value));
                Changed?.Invoke();
            }
        }

        /// <summary>Writes the settings to disk. PlayerPrefs also saves on quit; this makes it safe against a crash.</summary>
        public static void Save()
        {
            PlayerPrefs.Save();
        }

        /// <summary>Back to the defaults (full volume, vibration on, no easy controls, pitch not inverted, pause on focus loss, no VR, normal difficulty, mission, high graphics quality).</summary>
        public static void ResetToDefaults()
        {
            PlayerPrefs.DeleteKey(VolumeKey);
            PlayerPrefs.DeleteKey(VibrationKey);
            PlayerPrefs.DeleteKey(EasyControlsKey);
            PlayerPrefs.DeleteKey(InvertPitchKey);
            PlayerPrefs.DeleteKey(PauseOnFocusLossKey);
            PlayerPrefs.DeleteKey(VirtualRealityKey);
            PlayerPrefs.DeleteKey(DifficultyKey);
            PlayerPrefs.DeleteKey(GameModeKey);
            PlayerPrefs.DeleteKey(GraphicsQualityKey);
            AudioListener.volume = Volume;
            Changed?.Invoke();
        }

        /// <summary>The saved volume is set before the first scene, so the game never starts at the wrong one.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyOnStart()
        {
            AudioListener.volume = Volume;
        }

        private static bool GetBool(string key, bool fallback) => PlayerPrefs.GetInt(key, fallback ? 1 : 0) != 0;

        private static void SetBool(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            Changed?.Invoke();
        }
    }
}
