using FlightSimulator.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Victory and game over screen. It stays hidden until <see cref="MatchManager.Ended"/>, then shows
    /// the result with Retry and Main menu. What the buttons do is up to the <see cref="MatchManager"/>;
    /// this class only shows the screen. The buttons are read by a <see cref="MenuNavigator"/>, which
    /// runs on unscaled time because time is frozen while the screen is up.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class EndScreen : MonoBehaviour
    {
        private const string VisibleClass = "end-screen--visible";
        private const string GameOverClass = "end-screen--game-over";
        private const string SelectedClass = "end-button--selected";

        [Tooltip("Match whose end this screen shows. Found in the scene when left empty.")]
        [SerializeField] private MatchManager match;

        [Tooltip("Seconds after the screen shows during which presses are ignored, so a button held to fire does not pick Retry straight away.")]
        [SerializeField, Min(0f)] private float inputDelay = 0.5f;

        private VisualElement screen;
        private Label title;
        private Label detail;
        private Label scoreLine;
        private Button retryButton;
        private Button menuButton;
        private MenuNavigator menu;

        private void Awake()
        {
            if (match == null)
            {
                match = FindAnyObjectByType<MatchManager>();
            }

            menu = new MenuNavigator(SelectedClass);
        }

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            screen = root?.Q<VisualElement>("end-screen");
            title = root?.Q<Label>("end-title");
            detail = root?.Q<Label>("end-detail");
            scoreLine = root?.Q<Label>("end-score");
            Button retry = root?.Q<Button>("retry-button");
            Button mainMenu = root?.Q<Button>("menu-button");

            // Fail fast, like the HUD: a renamed element would otherwise throw when the match ends.
            if (match == null || screen == null || title == null || detail == null || scoreLine == null || retry == null || mainMenu == null)
            {
                Debug.LogError($"{name}: EndScreen needs a MatchManager and the end-screen elements in the UXML.", this);
                enabled = false;
                return;
            }

            retryButton = retry;
            menuButton = mainMenu;
            menu.Clear();
            menu.Add(retry, match.Retry);
            menu.Add(mainMenu, match.GoToMainMenu);

            screen.RemoveFromClassList(VisibleClass);
            match.Ended += OnMatchEnded;
        }

        private void OnDisable()
        {
            menu.Close();
            if (match != null)
            {
                match.Ended -= OnMatchEnded;
            }
        }

        private void OnDestroy()
        {
            menu.Dispose();
        }

        private void Update()
        {
            menu.Tick();
        }

        private void OnMatchEnded(MatchManager endedMatch)
        {
            bool won = endedMatch.Result == MatchResult.Victory;
            int downed = endedMatch.EnemyCount - endedMatch.EnemiesLeft;

            title.text = won ? "VICTORY" : "GAME OVER";
            string mode = GameModeText.Title(endedMatch.Mode);
            detail.text = won
                ? $"{mode} - All {endedMatch.EnemyCount} enemies down"
                : $"{mode} - No lives left - {downed} of {endedMatch.EnemyCount} enemies down";
            screen.EnableInClassList(GameOverClass, !won);
            scoreLine.text = ScoreLine(endedMatch);
            if (endedMatch.IsShared)
            {
                detail.text = endedMatch.SharedResult;
            }

            // The navigator skips disabled buttons, so a hidden Retry cannot be picked either.
            retryButton.SetEnabled(endedMatch.CanRetry);
            retryButton.style.display = endedMatch.CanRetry ? DisplayStyle.Flex : DisplayStyle.None;

            // Main menu stays visible but greyed out until there is a menu scene to go to.
            menuButton.SetEnabled(endedMatch.CanGoToMainMenu);

            screen.AddToClassList(VisibleClass);
            menu.Open(inputDelay);
        }

        /// <summary>The difficulty, the final score and best score at that difficulty (when the match keeps them) and the time played, as m:ss.</summary>
        private static string ScoreLine(MatchManager endedMatch)
        {
            int seconds = Mathf.FloorToInt(endedMatch.MatchTime);
            string time = $"TIME {seconds / 60}:{seconds % 60:00}";
            string level = endedMatch.Difficulty.ToString().ToUpperInvariant();
            if (endedMatch.IsShared)
            {
                // The difficulty is the host's, and the kills are on the scoreboard.
                return time;
            }

            ScoreManager score = endedMatch.GetComponent<ScoreManager>();
            if (score == null)
            {
                return $"{level}      {time}";
            }

            string best = score.IsNewHighScore ? "NEW BEST" : $"BEST {score.HighScore}";
            return $"{level}      SCORE {score.Score}      {best}      {time}";
        }
    }
}
