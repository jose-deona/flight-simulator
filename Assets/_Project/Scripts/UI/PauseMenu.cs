using FlightSimulator.City;
using FlightSimulator.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Pause menu. The Pause action (Options / Start on the controller, Esc on the keyboard) asks the
    /// <see cref="MatchManager"/> to pause, and this screen shows Resume, Restart and Main menu while
    /// the match is paused, under a short mission status (time, enemies, lives, score and city seed).
    /// Controls shows the <see cref="ControlsPanel"/> on top. Pressing Pause again resumes, or goes back
    /// from the controls. Freezing the game and leaving the match are up to the
    /// MatchManager; this class only reads the button and shows the screen.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class PauseMenu : MonoBehaviour
    {
        private const string VisibleClass = "pause-screen--visible";
        private const string SelectedClass = "pause-button--selected";
        private const string GameMapName = "Game";
        private const string PauseActionName = "Pause";
        private const int ControlsIndex = 1;

        [Tooltip("Match this menu pauses. Found in the scene when left empty.")]
        [SerializeField] private MatchManager match;

        [Tooltip("Actions asset with a \"Game\" map holding the Pause action (Assets/_Project/Input/PlaneControls).")]
        [SerializeField] private InputActionAsset controls;

        [Tooltip("Seconds after the menu shows during which presses are ignored, so a button held while flying does not pick something straight away.")]
        [SerializeField, Min(0f)] private float inputDelay = 0.2f;

        private VisualElement screen;
        private Label status;
        private ScoreManager score;
        private CityGenerator city;
        private InputAction pause;
        private MenuNavigator menu;
        private ControlsPanel controlsPanel;

        /// <summary>Resume was picked with a button that is still held down.</summary>
        private bool resumePending;

        private void Awake()
        {
            if (match == null)
            {
                match = FindAnyObjectByType<MatchManager>();
            }

            // Both optional: the status just leaves out the score or the seed when there is none.
            score = match != null ? match.GetComponent<ScoreManager>() : null;
            city = FindAnyObjectByType<CityGenerator>();

            pause = controls != null ? controls.FindActionMap(GameMapName)?.FindAction(PauseActionName) : null;
            menu = new MenuNavigator(SelectedClass);
        }

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            screen = root?.Q<VisualElement>("pause-screen");
            status = root?.Q<Label>("pause-status");
            Button resume = root?.Q<Button>("resume-button");
            Button controlsButton = root?.Q<Button>("pause-controls-button");
            Button restart = root?.Q<Button>("restart-button");
            Button mainMenu = root?.Q<Button>("pause-menu-button");
            controlsPanel?.Dispose();
            controlsPanel = ControlsPanel.Find(root, controls, OnControlsClosed);

            // Fail fast, like the end screen: a renamed element or action would otherwise throw mid-match.
            if (match == null || pause == null || screen == null || status == null || resume == null || controlsButton == null || restart == null || mainMenu == null || controlsPanel == null)
            {
                Debug.LogError($"{name}: PauseMenu needs a MatchManager, the Game/Pause action, the pause-screen elements and the ControlsPanel template in the UXML.", this);
                enabled = false;
                return;
            }

            menu.Clear();
            menu.Add(resume, RequestResume);
            menu.Add(controlsButton, ShowControls);
            menu.Add(restart, match.Retry);
            menu.Add(mainMenu, match.GoToMainMenu);

            // Main menu stays visible but greyed out until there is a menu scene to go to.
            mainMenu.SetEnabled(match.CanGoToMainMenu);

            Hide();
            pause.Enable();
            match.Paused += OnPaused;
            match.Resumed += OnResumed;
        }

        private void OnDisable()
        {
            menu.Close();
            controlsPanel?.Hide();
            pause?.Disable();
            if (match != null)
            {
                match.Paused -= OnPaused;
                match.Resumed -= OnResumed;
            }
        }

        private void OnDestroy()
        {
            menu.Dispose();
            controlsPanel?.Dispose();
        }

        private void Update()
        {
            if (pause.WasPressedThisFrame())
            {
                // The MatchManager ignores the press on top of the end screen.
                if (controlsPanel.IsOpen)
                {
                    controlsPanel.Close();
                }
                else if (match.IsPaused)
                {
                    match.Resume();
                }
                else
                {
                    match.Pause();
                }

                return;
            }

            // While the controls are up they read the buttons, so one press is not read twice.
            if (controlsPanel.IsOpen)
            {
                controlsPanel.Tick();
                return;
            }

            // Cross also drops flares and Space also fires the gun, so the plane only gets its
            // controls back once the button that picked Resume has been let go.
            if (resumePending && !menu.IsSubmitHeld)
            {
                match.Resume();
                return;
            }

            menu.Tick();
        }

        private void RequestResume()
        {
            resumePending = true;
        }

        private void ShowControls()
        {
            menu.Close();
            controlsPanel.Open(inputDelay);
        }

        private void OnControlsClosed()
        {
            menu.Open(inputDelay, ControlsIndex);
        }

        private void OnPaused(MatchManager pausedMatch)
        {
            status.text = StatusText(pausedMatch);
            screen.AddToClassList(VisibleClass);
            resumePending = false;
            menu.Open(inputDelay);
        }

        private void OnResumed(MatchManager resumedMatch)
        {
            Hide();
        }

        /// <summary>Two lines: time, enemies and lives, then score and city seed when the scene has them.</summary>
        private string StatusText(MatchManager pausedMatch)
        {
            int seconds = Mathf.FloorToInt(pausedMatch.MatchTime);
            string line = $"TIME {seconds / 60}:{seconds % 60:00}      ENEMIES {pausedMatch.EnemiesLeft}/{pausedMatch.EnemyCount}";
            if (pausedMatch.Player != null)
            {
                line += $"      LIVES {pausedMatch.Player.Lives}/{pausedMatch.Player.StartingLives}";
            }

            string second = "";
            if (score != null)
            {
                second = $"SCORE {score.Score}";
            }

            if (city != null)
            {
                second += (second.Length > 0 ? "      " : "") + $"CITY {city.Seed}";
            }

            return second.Length > 0 ? line + "\n" + second : line;
        }

        private void Hide()
        {
            screen.RemoveFromClassList(VisibleClass);
            resumePending = false;
            menu.Close();
            controlsPanel.Hide();
        }
    }
}
