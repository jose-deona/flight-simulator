using FlightSimulator.Online;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Start menu, the first scene of the build. Play loads the match, Play online opens the
    /// <see cref="OnlinePanel"/> to create or join a game, Controls shows the
    /// <see cref="ControlsPanel"/>, Options the <see cref="OptionsPanel"/> and Quit closes the game (or stops Play mode in the editor). The buttons are read by a <see cref="MenuNavigator"/>, so the
    /// menu works with the controller alone, the keyboard or the mouse.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MainMenu : MonoBehaviour
    {
        private const string SelectedClass = "menu-button--selected";
        private const int OnlineIndex = 1;
        private const int ControlsIndex = 2;
        private const int OptionsIndex = 3;

        [Tooltip("Scene loaded by Play. It has to be in the Build Settings.")]
        [SerializeField] private string gameScene = "CityScene";

        [Tooltip("Seconds after the menu shows during which presses are ignored, so the button pressed on the end screen to come back does not press Play too.")]
        [SerializeField, Min(0f)] private float inputDelay = 0.3f;

        [Tooltip("Player controls (PlaneControls), read by the Controls screen to show the keys. Without it the screen shows the text written in its template.")]
        [SerializeField] private InputActionAsset controls;

        [Tooltip("Network session created when the player goes online (OnlineSession prefab).")]
        [SerializeField] private OnlineSession onlineSession;

        private MenuNavigator menu;
        private OnlinePanel onlinePanel;
        private ControlsPanel controlsPanel;
        private OptionsPanel optionsPanel;

        private void Awake()
        {
            // Coming back from a match that ended frozen must not leave the menu frozen or silent.
            Time.timeScale = 1f;
            AudioListener.pause = false;

            menu = new MenuNavigator(SelectedClass);
        }

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            Button play = root?.Q<Button>("play-button");
            Button onlineButton = root?.Q<Button>("online-button");
            Button controlsButton = root?.Q<Button>("controls-button");
            Button optionsButton = root?.Q<Button>("options-button");
            Button quit = root?.Q<Button>("quit-button");
            controlsPanel?.Dispose();
            controlsPanel = ControlsPanel.Find(root, controls, OnControlsClosed);
            optionsPanel?.Dispose();
            optionsPanel = OptionsPanel.Find(root, OnOptionsClosed);
            onlinePanel?.Dispose();
            onlinePanel = OnlinePanel.Find(root, onlineSession, OnOnlineClosed);

            // Fail fast, like the HUD: a renamed element would otherwise leave a menu that does nothing.
            if (play == null || onlineButton == null || controlsButton == null || optionsButton == null || quit == null || controlsPanel == null || optionsPanel == null || onlinePanel == null)
            {
                Debug.LogError($"{name}: MainMenu needs the play-button, online-button, controls-button, options-button and quit-button elements, the ControlsPanel, OptionsPanel and OnlinePanel templates in the UXML and the OnlineSession prefab.", this);
                enabled = false;
                return;
            }

            menu.Clear();
            menu.Add(play, Play);
            menu.Add(onlineButton, ShowOnline);
            menu.Add(controlsButton, ShowControls);
            menu.Add(optionsButton, ShowOptions);
            menu.Add(quit, Quit);

            // Back from an online game that was cut off: the online screen says what happened.
            if (OnlineSession.HasNotice)
            {
                onlinePanel.Open(inputDelay);
            }
            else
            {
                menu.Open(inputDelay);
            }
        }

        private void OnDisable()
        {
            menu.Close();
            controlsPanel?.Hide();
            optionsPanel?.Hide();
            onlinePanel?.Hide();
        }

        private void OnDestroy()
        {
            menu.Dispose();
            controlsPanel?.Dispose();
            optionsPanel?.Dispose();
            onlinePanel?.Dispose();
        }

        private void Update()
        {
            // While one of the screens over the menu is up it reads the buttons, so one press is not read twice.
            if (controlsPanel.IsOpen)
            {
                controlsPanel.Tick();
            }
            else if (optionsPanel.IsOpen)
            {
                optionsPanel.Tick();
            }
            else if (onlinePanel.IsOpen)
            {
                onlinePanel.Tick();
            }
            else
            {
                menu.Tick();
            }
        }

        /// <summary>Shows the online screen over the menu.</summary>
        public void ShowOnline()
        {
            menu.Close();
            onlinePanel.Open(inputDelay);
        }

        /// <summary>Shows the controls screen over the menu.</summary>
        public void ShowControls()
        {
            menu.Close();
            controlsPanel.Open(inputDelay);
        }

        /// <summary>Shows the options screen over the menu.</summary>
        public void ShowOptions()
        {
            menu.Close();
            optionsPanel.Open(inputDelay);
        }

        /// <summary>Starts a match. Does nothing while the game scene is not in the build.</summary>
        public void Play()
        {
            if (!Application.CanStreamedLevelBeLoaded(gameScene))
            {
                Debug.LogWarning($"{name}: scene \"{gameScene}\" is not in the Build Settings.", this);
                return;
            }

            SceneManager.LoadScene(gameScene);
        }

        private void OnOnlineClosed()
        {
            menu.Open(inputDelay, OnlineIndex);
        }

        private void OnControlsClosed()
        {
            menu.Open(inputDelay, ControlsIndex);
        }

        private void OnOptionsClosed()
        {
            menu.Open(inputDelay, OptionsIndex);
        }

        /// <summary>Closes the game, or stops Play mode when running in the editor.</summary>
        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
