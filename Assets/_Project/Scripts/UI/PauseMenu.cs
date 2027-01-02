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
    /// Controls shows the <see cref="ControlsPanel"/> on top, and Options the <see cref="OptionsPanel"/>. Restart and Main menu throw the match
    /// away, so they ask first in the same box, with NO selected. Pressing Pause again resumes, or goes
    /// back from the controls, the options or the question. In a match shared with other players there is
    /// no Restart, and the screen says that the others keep flying. Freezing the game and leaving the match are up to the
    /// MatchManager; this class only reads the button and shows the screen.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class PauseMenu : MonoBehaviour
    {
        private const string VisibleClass = "pause-screen--visible";
        private const string SelectedClass = "pause-button--selected";
        private const string GameMapName = "Game";
        private const string PauseActionName = "Pause";
        private const string ConfirmingClass = "pause-box--confirming";
        private const int ControlsIndex = 1;
        private const int OptionsIndex = 2;
        private const int RestartIndex = 3;
        private const int MainMenuIndex = 4;
        private const string MenuHint = "STICK / ARROWS: MOVE      CROSS / ENTER: SELECT      OPTIONS / ESC: RESUME";
        private const string ConfirmHint = "STICK / ARROWS: MOVE      CROSS / ENTER: SELECT      CIRCLE / ESC: BACK";

        [Tooltip("Match this menu pauses. Found in the scene when left empty.")]
        [SerializeField] private MatchManager match;

        [Tooltip("Actions asset with a \"Game\" map holding the Pause action (Assets/_Project/Input/PlaneControls).")]
        [SerializeField] private InputActionAsset controls;

        [Tooltip("Seconds after the menu shows during which presses are ignored, so a button held while flying does not pick something straight away.")]
        [SerializeField, Min(0f)] private float inputDelay = 0.2f;

        private VisualElement screen;
        private VisualElement box;
        private Label status;
        private Label question;
        private Label hint;
        private ScoreManager score;
        private CityGenerator city;
        private InputAction pause;
        private MenuNavigator menu;
        private ControlsPanel controlsPanel;
        private OptionsPanel optionsPanel;

        /// <summary>NO and YES of the question Restart and Main menu ask.</summary>
        private MenuNavigator confirmMenu;

        /// <summary>Circle on the controller: NO. Esc and Options go back through the Pause action.</summary>
        private InputAction cancel;

        /// <summary>What YES does, and which pause button NO goes back to.</summary>
        private System.Action confirmed;
        private int confirmFrom;

        /// <summary>Unscaled time until which Pause does not resume: in a browser one Esc can both give the mouse back, which pauses, and arrive as a key.</summary>
        private float resumeFrom;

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
            confirmMenu = new MenuNavigator(SelectedClass);
            cancel = new InputAction("Cancel", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        /// <summary>True while Restart or Main menu is asking.</summary>
        private bool IsConfirming => confirmMenu.IsOpen;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            screen = root?.Q<VisualElement>("pause-screen");
            box = root?.Q<VisualElement>("pause-box");
            status = root?.Q<Label>("pause-status");
            question = root?.Q<Label>("pause-confirm-question");
            hint = root?.Q<Label>("pause-hint");
            Label title = root?.Q<Label>("pause-title");
            Label warning = root?.Q<Label>("pause-confirm-warning");
            Button no = root?.Q<Button>("confirm-no-button");
            Button yes = root?.Q<Button>("confirm-yes-button");
            Button resume = root?.Q<Button>("resume-button");
            Button controlsButton = root?.Q<Button>("pause-controls-button");
            Button optionsButton = root?.Q<Button>("pause-options-button");
            Button restart = root?.Q<Button>("restart-button");
            Button mainMenu = root?.Q<Button>("pause-menu-button");
            controlsPanel?.Dispose();
            controlsPanel = ControlsPanel.Find(root, controls, OnControlsClosed);
            optionsPanel?.Dispose();
            optionsPanel = OptionsPanel.Find(root, OnOptionsClosed);

            // Fail fast, like the end screen: a renamed element or action would otherwise throw mid-match.
            if (match == null || pause == null || screen == null || status == null || resume == null || controlsButton == null || optionsButton == null || restart == null || mainMenu == null || controlsPanel == null || optionsPanel == null
                || box == null || title == null || warning == null || question == null || hint == null || no == null || yes == null)
            {
                Debug.LogError($"{name}: PauseMenu needs a MatchManager, the Game/Pause action, the pause-screen elements (with the confirm box) and the ControlsPanel and OptionsPanel templates in the UXML.", this);
                enabled = false;
                return;
            }

            menu.Clear();
            menu.Add(resume, RequestResume);
            menu.Add(controlsButton, ShowControls);
            menu.Add(optionsButton, ShowOptions);
            menu.Add(restart, () => Ask("RESTART THE MISSION?", match.Retry, RestartIndex));
            menu.Add(mainMenu, () => Ask("LEAVE TO THE MAIN MENU?", match.GoToMainMenu, MainMenuIndex));

            if (match.IsShared)
            {
                title.text = "MENU";
                warning.text = "YOU WILL LEAVE THE ONLINE GAME";
            }

            // The navigator skips disabled buttons, so a hidden Restart cannot be picked either.
            restart.SetEnabled(match.CanRetry);
            restart.style.display = match.CanRetry ? DisplayStyle.Flex : DisplayStyle.None;

            confirmMenu.Clear();
            confirmMenu.Add(no, CancelConfirm);
            confirmMenu.Add(yes, () => confirmed?.Invoke());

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
            confirmMenu.Close();
            cancel.Disable();
            controlsPanel?.Hide();
            optionsPanel?.Hide();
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
            confirmMenu.Dispose();
            cancel.Dispose();
            controlsPanel?.Dispose();
            optionsPanel?.Dispose();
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
                else if (optionsPanel.IsOpen)
                {
                    optionsPanel.Close();
                }
                else if (IsConfirming)
                {
                    CancelConfirm();
                }
                else if (match.IsPaused)
                {
                    if (Time.unscaledTime >= resumeFrom)
                    {
                        match.Resume();
                    }
                }
                else
                {
                    match.Pause();
                }

                return;
            }

            // While the controls or the options are up they read the buttons, so one press is not read twice.
            if (controlsPanel.IsOpen)
            {
                controlsPanel.Tick();
                return;
            }

            if (optionsPanel.IsOpen)
            {
                optionsPanel.Tick();
                return;
            }

            if (IsConfirming)
            {
                if (cancel.WasPressedThisFrame())
                {
                    CancelConfirm();
                    return;
                }

                confirmMenu.Tick();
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

        /// <summary>Swaps the pause buttons for the question, with NO selected.</summary>
        private void Ask(string text, System.Action onYes, int from)
        {
            confirmed = onYes;
            confirmFrom = from;
            question.text = text;
            hint.text = ConfirmHint;
            box.AddToClassList(ConfirmingClass);
            menu.Close();
            confirmMenu.Open(inputDelay);
            cancel.Enable();
        }

        /// <summary>Back to the pause buttons, on the one that asked.</summary>
        private void CancelConfirm()
        {
            HideConfirm();
            menu.Open(inputDelay, confirmFrom);
        }

        private void HideConfirm()
        {
            box.RemoveFromClassList(ConfirmingClass);
            hint.text = MenuHint;
            confirmMenu.Close();
            cancel.Disable();
            confirmed = null;
        }

        private void OnControlsClosed()
        {
            menu.Open(inputDelay, ControlsIndex);
        }

        private void ShowOptions()
        {
            menu.Close();
            optionsPanel.Open(inputDelay);
        }

        private void OnOptionsClosed()
        {
            menu.Open(inputDelay, OptionsIndex);
        }

        private void OnPaused(MatchManager pausedMatch)
        {
            status.text = StatusText(pausedMatch);
            screen.AddToClassList(VisibleClass);
            resumePending = false;
            resumeFrom = Time.unscaledTime + inputDelay;
            menu.Open(inputDelay);
        }

        private void OnResumed(MatchManager resumedMatch)
        {
            Hide();
        }

        /// <summary>Two lines: time, enemies and lives, then the mode and the difficulty, and the score and city seed when the scene has them. In a free flight, the landings.</summary>
        private string StatusText(MatchManager pausedMatch)
        {
            int seconds = Mathf.FloorToInt(pausedMatch.MatchTime);
            string world = city != null ? $"      CITY {city.Seed}" : "";
            if (pausedMatch.IsShared)
            {
                return $"TIME {seconds / 60}:{seconds % 60:00}{world}\nTHE OTHERS KEEP FLYING";
            }

            if (pausedMatch.Player != null && pausedMatch.Player.TryGetComponent(out LandingJudge landings))
            {
                return $"TIME {seconds / 60}:{seconds % 60:00}      LANDINGS {landings.Landings}      BEST {landings.Best}\n{GameModeText.Title(pausedMatch.Mode)}{world}";
            }

            string line = $"TIME {seconds / 60}:{seconds % 60:00}      ENEMIES {pausedMatch.EnemiesLeft}/{pausedMatch.EnemyCount}";
            if (pausedMatch.Player != null)
            {
                line += $"      LIVES {pausedMatch.Player.Lives}/{pausedMatch.Player.StartingLives}";
            }

            string second = $"{GameModeText.Title(pausedMatch.Mode)}      {pausedMatch.Difficulty.ToString().ToUpperInvariant()}";
            if (score != null)
            {
                second += $"      SCORE {score.Score}";
            }

            return line + "\n" + second + world;
        }

        private void Hide()
        {
            screen.RemoveFromClassList(VisibleClass);
            resumePending = false;
            menu.Close();
            HideConfirm();
            controlsPanel.Hide();
            optionsPanel.Hide();
        }
    }
}
