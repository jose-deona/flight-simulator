using System;
using System.Collections.Generic;
using FlightSimulator.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Victory and game over screen. It stays hidden until <see cref="MatchManager.Ended"/>, then shows
    /// the result with Retry and Main menu. What the buttons do is up to the <see cref="MatchManager"/>;
    /// this class only shows the screen and reads the controls.
    ///
    /// The selection is kept here instead of in UI Toolkit's focus, so the stick, the d-pad, the
    /// arrows and the mouse all move the same highlight and one press never fires a button twice.
    /// Time is frozen while the screen is up, so everything here runs on unscaled time.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class EndScreen : MonoBehaviour
    {
        private const string VisibleClass = "end-screen--visible";
        private const string GameOverClass = "end-screen--game-over";
        private const string SelectedClass = "end-button--selected";

        /// <summary>How far the stick has to be pushed to move the selection one step.</summary>
        private const float StickThreshold = 0.5f;

        [Tooltip("Match whose end this screen shows. Found in the scene when left empty.")]
        [SerializeField] private MatchManager match;

        [Tooltip("Seconds after the screen shows during which presses are ignored, so a button held to fire does not pick Retry straight away.")]
        [SerializeField, Min(0f)] private float inputDelay = 0.5f;

        private VisualElement screen;
        private Label title;
        private Label detail;
        private Label scoreLine;
        private Button menuButton;
        private readonly List<Button> buttons = new List<Button>();
        private readonly List<Action> actions = new List<Action>();
        private int selected;

        private InputAction navigate;
        private InputAction submit;
        private int lastStep;
        private float acceptInputAt;

        private void Awake()
        {
            if (match == null)
            {
                match = FindAnyObjectByType<MatchManager>();
            }

            navigate = new InputAction("Navigate", InputActionType.Value, expectedControlType: "Vector2");
            navigate.AddBinding("<Gamepad>/dpad");
            navigate.AddBinding("<Gamepad>/leftStick");
            navigate.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            navigate.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            submit = new InputAction("Submit", InputActionType.Button);
            submit.AddBinding("<Gamepad>/buttonSouth");
            submit.AddBinding("<Keyboard>/enter");
            submit.AddBinding("<Keyboard>/numpadEnter");
            submit.AddBinding("<Keyboard>/space");
        }

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            screen = root?.Q<VisualElement>("end-screen");
            title = root?.Q<Label>("end-title");
            detail = root?.Q<Label>("end-detail");
            scoreLine = root?.Q<Label>("end-score");
            Button retry = root?.Q<Button>("retry-button");
            Button menu = root?.Q<Button>("menu-button");

            // Fail fast, like the HUD: a renamed element would otherwise throw when the match ends.
            if (match == null || screen == null || title == null || detail == null || scoreLine == null || retry == null || menu == null)
            {
                Debug.LogError($"{name}: EndScreen needs a MatchManager and the end-screen elements in the UXML.", this);
                enabled = false;
                return;
            }

            menuButton = menu;
            buttons.Clear();
            actions.Clear();
            AddButton(retry, match.Retry);
            AddButton(menu, match.GoToMainMenu);

            screen.RemoveFromClassList(VisibleClass);
            match.Ended += OnMatchEnded;
        }

        private void OnDisable()
        {
            navigate.Disable();
            submit.Disable();
            if (match != null)
            {
                match.Ended -= OnMatchEnded;
            }
        }

        private void OnDestroy()
        {
            navigate.Dispose();
            submit.Dispose();
        }

        private void Update()
        {
            if (!submit.enabled || Time.unscaledTime < acceptInputAt)
            {
                return;
            }

            // One step per push: the stick has to come back to the middle before it moves again.
            float vertical = navigate.ReadValue<Vector2>().y;
            int step = vertical > StickThreshold ? -1 : vertical < -StickThreshold ? 1 : 0;
            if (step != 0 && step != lastStep)
            {
                MoveSelection(step);
            }

            lastStep = step;

            if (submit.WasPressedThisFrame())
            {
                Press(selected);
            }
        }

        private void AddButton(Button button, Action action)
        {
            int index = buttons.Count;
            buttons.Add(button);
            actions.Add(action);

            // UI Toolkit's own focus would be a second selection next to ours. Clicks go through
            // Press too, so the mouse also waits for inputDelay.
            button.focusable = false;
            button.clicked += () => Press(index);
            button.RegisterCallback<PointerEnterEvent>(_ => Select(index));
        }

        private void OnMatchEnded(MatchManager endedMatch)
        {
            bool won = endedMatch.Result == MatchResult.Victory;
            int downed = endedMatch.EnemyCount - endedMatch.EnemiesLeft;

            title.text = won ? "VICTORY" : "GAME OVER";
            detail.text = won
                ? $"All {endedMatch.EnemyCount} enemies shot down"
                : $"No lives left - {downed} of {endedMatch.EnemyCount} enemies shot down";
            screen.EnableInClassList(GameOverClass, !won);
            scoreLine.text = ScoreLine(endedMatch);

            // Main menu stays visible but greyed out until there is a menu scene to go to.
            menuButton.SetEnabled(endedMatch.CanGoToMainMenu);

            screen.AddToClassList(VisibleClass);
            Select(0);
            lastStep = 0;
            acceptInputAt = Time.unscaledTime + inputDelay;
            navigate.Enable();
            submit.Enable();
        }

        /// <summary>Final score and best score (when the match keeps them) and the time played, as m:ss.</summary>
        private static string ScoreLine(MatchManager endedMatch)
        {
            int seconds = Mathf.FloorToInt(endedMatch.MatchTime);
            string time = $"TIME {seconds / 60}:{seconds % 60:00}";
            ScoreManager score = endedMatch.GetComponent<ScoreManager>();
            if (score == null)
            {
                return time;
            }

            string best = score.IsNewHighScore ? "NEW BEST" : $"BEST {score.HighScore}";
            return $"SCORE {score.Score}      {best}      {time}";
        }

        private void MoveSelection(int step)
        {
            for (int i = 1; i <= buttons.Count; i++)
            {
                int next = (selected + step * i + buttons.Count * i) % buttons.Count;
                if (buttons[next].enabledSelf)
                {
                    Select(next);
                    return;
                }
            }
        }

        private void Select(int index)
        {
            if (!buttons[index].enabledSelf)
            {
                return;
            }

            selected = index;
            for (int i = 0; i < buttons.Count; i++)
            {
                buttons[i].EnableInClassList(SelectedClass, i == selected);
            }
        }

        private void Press(int index)
        {
            if (Time.unscaledTime >= acceptInputAt && buttons[index].enabledSelf)
            {
                actions[index]();
            }
        }
    }
}
