using System;
using System.Collections.Generic;
using FlightSimulator.Flight;
using FlightSimulator.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FlightSimulator.Game
{
    /// <summary>
    /// Rules of a match: the player wins when every <see cref="Enemy"/> in the scene is down for good, whoever
    /// did it, and loses when <see cref="PlayerLives"/> runs out. A few seconds after the result is decided
    /// (so the last explosion can be watched) the match stops: time freezes, the sound pauses, the
    /// player's controls are switched off and <see cref="Ended"/> is raised for the end screen.
    ///
    /// It also owns pausing (<see cref="Pause"/>, <see cref="Resume"/>) and leaving the match
    /// (<see cref="Retry"/>, <see cref="GoToMainMenu"/>), so every screen that offers those buttons
    /// puts time back to normal before the scene changes. In a match shared with other players
    /// (<see cref="IsShared"/>) pausing only opens the menu, as time belongs to everyone, and the result
    /// comes from outside (<see cref="EndShared"/>). A free flight has no enemies and no last life, so it goes on
    /// until the player leaves.
    /// </summary>
    public class MatchManager : MonoBehaviour
    {
        private const string CameraMapName = "Camera";

        [Tooltip("The player's lives. Found in the scene when left empty.")]
        [SerializeField] private PlayerLives player;

        [Tooltip("Seconds between the result being decided and the end screen, to watch the last explosion.")]
        [SerializeField, Min(0f)] private float endScreenDelay = 2.5f;

        [Tooltip("Player controls (PlaneControls). Their Camera map is switched off while the match is paused or stopped, so the view cannot change under the menus. Optional.")]
        [SerializeField] private InputActionAsset controls;

        [Tooltip("Scene loaded by Main menu. The button is disabled while the scene is not in the Build Settings.")]
        [SerializeField] private string mainMenuScene = "MainMenu";

        [Tooltip("Pause the match when the game window loses focus (an Alt+Tab, say), so the plane is not left flying alone. The player can also turn it off in the Options; both have to be on.")]
        [SerializeField] private bool pauseOnFocusLoss = true;

        private readonly List<Enemy> enemies = new List<Enemy>();

        /// <summary>Time when the end screen is shown, or a negative number when it is not due.</summary>
        private float endTime = -1f;

        private float startTime;
        private float decidedTime;

        /// <summary>Whether the player's flight input was on before the pause, so Resume does not switch it on by mistake.</summary>
        private bool inputWasEnabled;

        /// <summary>Raised when an enemy goes down, before <see cref="Ended"/> if it was the last one.</summary>
        public event Action<MatchManager, Enemy> EnemyShotDown;

        /// <summary>
        /// Raised once, when the result is decided, a few seconds before <see cref="Ended"/>: the moment
        /// to settle the score, so the end screen already shows the final one.
        /// </summary>
        public event Action<MatchManager> Decided;

        /// <summary>Raised once, when the match stops and the end screen should show.</summary>
        public event Action<MatchManager> Ended;

        /// <summary>Raised when the match is paused, for the pause menu to show.</summary>
        public event Action<MatchManager> Paused;

        /// <summary>Raised when a paused match goes on again.</summary>
        public event Action<MatchManager> Resumed;

        /// <summary>The result, or <see cref="MatchResult.None"/> while the match goes on.</summary>
        public MatchResult Result { get; private set; }

        /// <summary>True once the result is decided, even during the short wait before the end screen.</summary>
        public bool IsDecided => Result != MatchResult.None;

        /// <summary>True once the match has stopped: time is frozen and the end screen is up.</summary>
        public bool HasEnded { get; private set; }

        /// <summary>True between <see cref="Pause"/> and <see cref="Resume"/>.</summary>
        public bool IsPaused { get; private set; }

        /// <summary>True between <see cref="WaitToStart"/> and <see cref="Begin"/>.</summary>
        public bool IsWaiting { get; private set; }

        /// <summary>
        /// True when other people are playing the same match. Pausing then lets go of the controls but
        /// time and sound go on, losing the focus does not pause, and the match cannot be restarted from
        /// here. Set it before the match starts.
        /// </summary>
        public bool IsShared { get; set; }

        /// <summary>How a shared match ended, in words, or null. Whoever decided it says so.</summary>
        public string SharedResult { get; private set; }

        /// <summary>False when restarting would leave the other players behind.</summary>
        public bool CanRetry => !IsShared;

        /// <summary>The match can be paused at any moment until the end screen is up.</summary>
        public bool CanPause => !HasEnded && !IsPaused;

        /// <summary>Times an enemy has to be brought down to win: one for each life of each of them.</summary>
        public int EnemyCount { get; private set; }

        /// <summary>How many of those are still to be done.</summary>
        public int EnemiesLeft { get; private set; }

        /// <summary>The player's lives, or null when the scene has none.</summary>
        public PlayerLives Player => player;

        /// <summary>
        /// The difficulty this match is flown at, read from <see cref="GameSettings"/> when it starts.
        /// Changing the setting during the match counts from the next one.
        /// </summary>
        public Difficulty Difficulty { get; private set; }

        /// <summary>The mode this match is played in, read from <see cref="GameSettings"/> when it starts.</summary>
        public GameMode Mode { get; private set; }

        /// <summary>Seconds played, stopping when the result is decided.</summary>
        public float MatchTime => (IsDecided ? decidedTime : Time.time) - startTime;

        public bool CanGoToMainMenu => !string.IsNullOrEmpty(mainMenuScene) && Application.CanStreamedLevelBeLoaded(mainMenuScene);

        private void Awake()
        {
            // A match that was left frozen (by a crash in the editor, say) must not start frozen.
            ResumeTime();
            startTime = Time.time;
            Difficulty = GameSettings.Difficulty;
            Mode = GameSettings.GameMode;

            if (player == null)
            {
                player = FindAnyObjectByType<PlayerLives>();
            }

            if (player == null)
            {
                Debug.LogError($"{name}: MatchManager found no PlayerLives in the scene.", this);
            }

            // A plane whose Enemy is switched off is on the player's side.
            foreach (Enemy enemy in FindObjectsByType<Enemy>())
            {
                if (enemy.enabled)
                {
                    enemies.Add(enemy);
                    EnemyCount += enemy.Lives;
                }
            }

            EnemiesLeft = EnemyCount;
            if (enemies.Count == 0 && !IsShared && Mode != GameMode.FreeFlight)
            {
                Debug.LogWarning($"{name}: no Enemy in the scene, so the match cannot be won.", this);
            }
        }

        private void OnEnable()
        {
            if (player != null)
            {
                player.OutOfLives += OnOutOfLives;
            }

            foreach (Enemy enemy in enemies)
            {
                enemy.ShotDown += OnEnemyShotDown;
            }
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.OutOfLives -= OnOutOfLives;
            }

            foreach (Enemy enemy in enemies)
            {
                if (enemy != null)
                {
                    enemy.ShotDown -= OnEnemyShotDown;
                }
            }
        }

        // Time.timeScale and AudioListener.pause outlive the scene: never leave them set.
        private void OnDestroy()
        {
            if (HasEnded || IsPaused || IsWaiting)
            {
                ResumeTime();
            }
        }

        private void Update()
        {
            if (endTime >= 0f && Time.time >= endTime)
            {
                endTime = -1f;
                StopMatch();
            }

            // In a browser Esc gives the mouse back to the player and the game may never see the key.
            if (CanPause && player != null && player.TryGetComponent(out PlayerPlaneInput input) && input.HasLostMouse)
            {
                Pause();
            }
        }

        // A batch-mode run (a test or a build server) never has the focus, so it would start paused.
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && !IsShared && pauseOnFocusLoss && GameSettings.PauseOnFocusLoss && !Application.isBatchMode)
            {
                Pause();
            }
        }

        /// <summary>
        /// Holds a match that has just loaded, with everything in its place and time stopped, until
        /// <see cref="Begin"/>: a shared match starts at the same moment for everyone.
        /// </summary>
        public void WaitToStart()
        {
            IsWaiting = true;
            Freeze();
        }

        /// <summary>Lets a match held by <see cref="WaitToStart"/> start.</summary>
        public void Begin()
        {
            if (IsWaiting)
            {
                IsWaiting = false;
                ResumeTime();
            }
        }

        /// <summary>
        /// Freezes the match: time, sound and the player's controls (only the controls when it is
        /// <see cref="IsShared"/>). Does nothing once it has ended.
        /// </summary>
        public void Pause()
        {
            if (!CanPause)
            {
                return;
            }

            IsPaused = true;
            inputWasEnabled = SetPlayerControls(false);
            if (!IsShared)
            {
                Freeze();
            }

            Paused?.Invoke(this);
        }

        /// <summary>Lets a paused match go on, with the controls as they were before the pause.</summary>
        public void Resume()
        {
            if (!IsPaused)
            {
                return;
            }

            IsPaused = false;
            if (!IsWaiting)
            {
                ResumeTime();
            }

            SetPlayerControls(inputWasEnabled);
            Resumed?.Invoke(this);
        }

        /// <summary>Plays the same scene again from the start. Does nothing in a shared match.</summary>
        public void Retry()
        {
            if (!CanRetry)
            {
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex < 0)
            {
                Debug.LogWarning($"{name}: cannot reload {scene.name}, it is not in the Build Settings.", this);
                return;
            }

            ResumeTime();
            SceneManager.LoadScene(scene.buildIndex);
        }

        /// <summary>Goes back to the main menu. Does nothing while that scene is not in the build.</summary>
        public void GoToMainMenu()
        {
            if (!CanGoToMainMenu)
            {
                Debug.LogWarning($"{name}: scene \"{mainMenuScene}\" is not in the Build Settings.", this);
                return;
            }

            ResumeTime();
            SceneManager.LoadScene(mainMenuScene);
        }

        private void OnEnemyShotDown(Enemy enemy)
        {
            EnemiesLeft = Mathf.Max(0, EnemiesLeft - 1);
            EnemyShotDown?.Invoke(this, enemy);

            if (EnemiesLeft == 0)
            {
                Decide(MatchResult.Victory);
            }
        }

        private void OnOutOfLives(PlaneLives lives)
        {
            // The others may still be flying.
            if (!IsShared)
            {
                Decide(MatchResult.GameOver);
            }
        }

        /// <summary>Ends a shared match with the result for this player. Only the first call counts.</summary>
        /// <param name="description">Who won, for the end screen.</param>
        public void EndShared(MatchResult result, string description)
        {
            if (IsShared && !IsDecided)
            {
                SharedResult = description;
                Decide(result);
            }
        }

        /// <summary>The first result wins: shooting down the last enemy while going down counts as a victory, and the other way round.</summary>
        private void Decide(MatchResult result)
        {
            if (IsDecided)
            {
                return;
            }

            Result = result;
            decidedTime = Time.time;
            endTime = Time.time + endScreenDelay;
            Decided?.Invoke(this);
        }

        private void StopMatch()
        {
            // A shared match can end with the menu open, which would cover the end screen.
            Resume();
            HasEnded = true;
            Freeze();
            SetPlayerControls(false);
            Ended?.Invoke(this);
        }

        private static void Freeze()
        {
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        /// <summary>
        /// Switches the player's flight input and the camera controls on or off, so the buttons used
        /// on a menu do not fly the plane or turn the view underneath it.
        /// </summary>
        /// <returns>Whether the flight input was on before the change.</returns>
        private bool SetPlayerControls(bool on)
        {
            bool wasOn = false;
            if (player != null && player.TryGetComponent(out PlayerPlaneInput input))
            {
                wasOn = input.enabled;
                input.enabled = on;
            }

            // The cameras read their own map; when the scene loads they enable it again themselves.
            InputActionMap cameraMap = controls != null ? controls.FindActionMap(CameraMapName) : null;
            if (on)
            {
                cameraMap?.Enable();
            }
            else
            {
                cameraMap?.Disable();
            }

            return wasOn;
        }

        private static void ResumeTime()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }
}
