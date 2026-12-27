using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FlightSimulator.Online;
using FlightSimulator.Settings;
using FlightSimulator.Web;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Online screen of the main menu, from its own template (OnlinePanel.uxml). Create game opens a new
    /// one; Join game asks for the code of a friend's. Both ask for a nickname, which is remembered. Code
    /// and nickname are typed, pasted with Ctrl+V or chosen with the controller, up and down for the
    /// letter and left and right for the place (<see cref="TextEntry"/>). While it connects it says so and
    /// can be cancelled, and when something fails it says what. Once in the game, everyone sees who is
    /// in, and the host chooses who fights whom and starts it when they want.
    ///
    /// Not a component: like the <see cref="OptionsPanel"/>, the menu creates it with <see cref="Find"/>,
    /// opens it from a button and calls <see cref="Tick"/> while it is open.
    /// </summary>
    public sealed class OnlinePanel : IDisposable
    {
        private const string PanelName = "online-panel";
        private const string VisibleClass = "online-panel--visible";
        private const string WritingClass = "online-box--writing";
        private const string BusyClass = "online-box--busy";
        private const string LobbyClass = "online-box--lobby";
        private const string SelectedClass = "online-button--selected";
        private const string LetterClass = "online-letter";
        private const string LetterSmallClass = "online-letter--small";
        private const string LetterSelectedClass = "online-letter--selected";
        private const string TeamsClass = "online-box--teams";
        private const string PlayerClass = "online-player";
        private const string PlayerMeClass = "online-player--me";
        private const string PlayerRivalClass = "online-player--rival";
        private const string PlayerSmallClass = "online-player--small";

        /// <summary>Players of one team that fit in the lobby at full size.</summary>
        private const int TeamRows = 4;
        private const string CodeLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        private const int CodeLength = 6;
        private const string ChooseHint = "STICK / ARROWS: MOVE      CROSS / ENTER: SELECT      CIRCLE / ESC: BACK";
        private const string CodeHint = "TYPE IT, PASTE IT WITH CTRL+V, OR USE THE STICK      CROSS / ENTER: JOIN      CIRCLE / ESC: BACK";
        private const string NameHint = "TYPE IT, OR USE THE STICK      CROSS / ENTER: DONE      CIRCLE / ESC: BACK";
        private const string BusyHint = "CIRCLE / ESC: CANCEL";
        private const string LobbyHint = "STICK / ARROWS: MOVE AND CHANGE      CROSS / ENTER: SELECT      CIRCLE / ESC: LEAVE";

        /// <summary>How far the stick has to be pushed to count.</summary>
        private const float StickThreshold = 0.5f;

        /// <summary>Seconds a direction is held before it repeats, and between repeats, to go through the letters quickly.</summary>
        private const float FirstRepeat = 0.4f;
        private const float NextRepeat = 0.09f;

        /// <summary>Seconds before writing starts, so the key that opened this step is not written or taken for done.</summary>
        private const float WritingDelay = 0.15f;

        /// <summary>Seconds before the lobby takes presses, so nobody starts or leaves the game by accident.</summary>
        private const float LobbyDelay = 0.3f;

        private enum Step
        {
            Closed,
            Choose,
            Code,
            Name,
            Busy,
            Lobby,
        }

        private readonly VisualElement panel;
        private readonly VisualElement box;
        private readonly Label message;
        private readonly Label hint;
        private readonly VisualElement letterRow;
        private readonly VisualElement playerList;
        private readonly Button startButton;
        private readonly VisualElement firstTeam;
        private readonly VisualElement secondTeam;
        private readonly Button modeButton;
        private readonly Button teamButton;
        private readonly List<OnlinePlane> players = new List<OnlinePlane>();
        private readonly TextEntry code = new TextEntry(CodeLength, CodeLetters, true);
        private readonly TextEntry nickname = new TextEntry(Nickname.LongestLength, Nickname.Letters, false);
        private readonly MenuNavigator menu;
        private readonly MenuNavigator lobbyMenu;
        private readonly InputAction navigate;
        private readonly InputAction submit;
        private readonly InputAction cancel;
        private readonly OnlineSession sessionPrefab;
        private readonly Action closed;

        private Step step;
        private bool joining;
        private float copiedUntil;
        private Vector2Int held;
        private float repeatAt;
        private float acceptInputAt;

        /// <summary>Goes up each time the player starts or cancels, so a late answer to an old try is ignored.</summary>
        private int attempt;

        private OnlinePanel(VisualElement panel, OnlineSession sessionPrefab, Action closed)
        {
            this.panel = panel;
            this.sessionPrefab = sessionPrefab;
            this.closed = closed;
            box = panel.Q<VisualElement>("online-box");
            message = panel.Q<Label>("online-message");
            hint = panel.Q<Label>("online-hint");

            letterRow = panel.Q<VisualElement>("online-letters");
            playerList = panel.Q<VisualElement>("online-players");
            startButton = panel.Q<Button>("online-start-button");
            modeButton = panel.Q<Button>("online-mode-button");
            teamButton = panel.Q<Button>("online-team-button");
            firstTeam = panel.Q<VisualElement>("online-first-team");
            secondTeam = panel.Q<VisualElement>("online-second-team");
            letterRow.Clear();
            playerList.Clear();
            firstTeam.Clear();
            secondTeam.Clear();

            menu = new MenuNavigator(SelectedClass);
            menu.Add(panel.Q<Button>("online-create-button"), () => AskName(false));
            menu.Add(panel.Q<Button>("online-join-button"), StartJoining);
            menu.Add(panel.Q<Button>("online-back-button"), Close);

            lobbyMenu = new MenuNavigator(SelectedClass);
            lobbyMenu.Add(startButton, () => OnlineMatch.Current?.StartGame());
            lobbyMenu.Add(modeButton, () => ChangeMode(1), ChangeMode);
            lobbyMenu.Add(teamButton, SwitchTeam, _ => SwitchTeam());
            lobbyMenu.Add(panel.Q<Button>("online-copy-button"), CopyCode);
            lobbyMenu.Add(panel.Q<Button>("online-leave-button"), GoBack);

            // Only the arrows and not WASD, which here are letters.
            navigate = new InputAction("Navigate", InputActionType.Value, expectedControlType: "Vector2");
            navigate.AddBinding("<Gamepad>/dpad");
            navigate.AddBinding("<Gamepad>/leftStick");
            navigate.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");

            submit = new InputAction("Submit", InputActionType.Button);
            submit.AddBinding("<Gamepad>/buttonSouth");
            submit.AddBinding("<Keyboard>/enter");
            submit.AddBinding("<Keyboard>/numpadEnter");

            cancel = new InputAction("Cancel", InputActionType.Button);
            cancel.AddBinding("<Gamepad>/buttonEast");
            cancel.AddBinding("<Keyboard>/escape");

            Show(Step.Closed);
        }

        /// <summary>True while the screen is showing.</summary>
        public bool IsOpen => step != Step.Closed;

        /// <summary>
        /// Finds the online template under <paramref name="root"/>, or returns null when the menu's UXML
        /// has none, an element is missing or there is no session prefab. <paramref name="closed"/> runs
        /// when the player goes back.
        /// </summary>
        public static OnlinePanel Find(VisualElement root, OnlineSession sessionPrefab, Action closed)
        {
            VisualElement panel = root?.Q<VisualElement>(PanelName);
            string[] needed =
            {
                "online-box", "online-create-button", "online-join-button", "online-back-button", "online-letters", "online-message", "online-hint",
                "online-players", "online-start-button", "online-mode-button", "online-team-button", "online-first-team", "online-second-team", "online-copy-button", "online-leave-button",
            };

            if (panel == null || sessionPrefab == null || Array.Exists(needed, elementName => panel.Q(elementName) == null))
            {
                return null;
            }

            return new OnlinePanel(panel, sessionPrefab, closed);
        }

        /// <summary>
        /// Shows the screen, with what happened to the last online game if the player has not been told.
        /// Presses are ignored for <paramref name="inputDelay"/> seconds.
        /// </summary>
        public void Open(float inputDelay)
        {
            Choose(OnlineSession.TakeNotice(), inputDelay);
        }

        /// <summary>Hides the screen and hands control back to the menu that opened it.</summary>
        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            Show(Step.Closed);
            closed?.Invoke();
        }

        /// <summary>Hides the screen without telling the menu, for when the menu itself goes away.</summary>
        public void Hide()
        {
            Show(Step.Closed);
        }

        /// <summary>Reads the controls while the screen is open. Call it instead of the menu's own Tick.</summary>
        public void Tick()
        {
            if (step == Step.Closed || Time.unscaledTime < acceptInputAt)
            {
                return;
            }

            if (cancel.WasPressedThisFrame())
            {
                GoBack();
                return;
            }

            if (step == Step.Choose)
            {
                menu.Tick();
            }
            else if (step == Step.Code)
            {
                TickWriting(code);
            }
            else if (step == Step.Name)
            {
                TickWriting(nickname);
            }
            else if (step == Step.Lobby)
            {
                ShowLobby();
                lobbyMenu.Tick();
            }
        }

        public void Dispose()
        {
            Show(Step.Closed);
            menu.Dispose();
            lobbyMenu.Dispose();
            navigate.Dispose();
            submit.Dispose();
            cancel.Dispose();
        }

        private void GoBack()
        {
            switch (step)
            {
                case Step.Choose:
                    Close();
                    break;
                case Step.Code:
                    Choose("", 0f);
                    break;
                case Step.Name when joining:
                    AskCode("CODE OF THE GAME");
                    break;
                case Step.Name:
                    Choose("", 0f);
                    break;
                case Step.Busy:
                case Step.Lobby:
                    attempt++;
                    OnlineSession.Current?.Leave();
                    Choose("", 0f);
                    break;
            }
        }

        private void Choose(string text, float inputDelay)
        {
            Show(Step.Choose);
            message.text = text ?? "";
            acceptInputAt = Time.unscaledTime + inputDelay;
            menu.Open(inputDelay);
        }

        private void StartJoining()
        {
            code.Clear();
            AskCode("CODE OF THE GAME");
        }

        private void AskCode(string text)
        {
            Show(Step.Code);
            message.text = text;
            acceptInputAt = Time.unscaledTime + WritingDelay;
            ShowText(code);
        }

        /// <summary>Asks for the nickname, with the last one already written, before going online.</summary>
        private void AskName(bool toJoin)
        {
            joining = toJoin;
            Show(Step.Name);
            message.text = "YOUR NICKNAME";
            acceptInputAt = Time.unscaledTime + WritingDelay;
            nickname.Clear();
            nickname.Paste(GameSettings.Nickname);
            ShowText(nickname);
        }

        private void GoOnline()
        {
            string playerName = nickname.Text;
            GameSettings.Nickname = playerName;
            GameSettings.Save();
            if (joining)
            {
                string text = code.Text;
                Connect("JOINING THE GAME...", () => OnlineSession.JoinAsync(sessionPrefab, text, playerName));
            }
            else
            {
                Connect("CREATING THE GAME...", () => OnlineSession.HostAsync(sessionPrefab, playerName));
            }
        }

        /// <summary>Goes online and, when it works, waits with the others for the host to start.</summary>
        private async void Connect(string text, Func<Task> connect)
        {
            int thisAttempt = ++attempt;
            Show(Step.Busy);
            message.text = text;
            try
            {
                await connect();
                if (thisAttempt == attempt && step == Step.Busy)
                {
                    WaitInLobby();
                }
            }
            catch (Exception failure)
            {
                if (failure is not OnlineException || failure.InnerException != null)
                {
                    Debug.LogWarning($"Could not go online: {failure.InnerException ?? failure}");
                }

                if (thisAttempt == attempt && step == Step.Busy)
                {
                    string reason = failure is OnlineException ? failure.Message : "SOMETHING WENT WRONG. TRY AGAIN";
                    if (joining)
                    {
                        // With the code still there, to correct it.
                        AskCode(reason);
                    }
                    else
                    {
                        Choose(reason, 0f);
                    }
                }
            }
        }

        private void WaitInLobby()
        {
            Show(Step.Lobby);
            code.Clear();
            code.Paste(OnlineSession.Current.Code);
            ShowText(code);
            ShowLobby();
            lobbyMenu.Open(LobbyDelay);
        }

        /// <summary>Who is in the game and what everyone is waiting for. It changes as players come and go.</summary>
        private void ShowLobby()
        {
            OnlineMatch match = OnlineMatch.Current;
            if (match == null)
            {
                return;
            }

            bool teams = OnlineRules.Current != null && OnlineRules.Current.Mode == OnlineMode.Teams;
            box.EnableInClassList(TeamsClass, teams);
            if (teams)
            {
                ListPlayers(firstTeam, OnlineRules.FirstSide);
                ListPlayers(secondTeam, OnlineRules.SecondSide);
            }
            else
            {
                ListPlayers(playerList);
            }

            startButton.style.display = match.IsServer ? DisplayStyle.Flex : DisplayStyle.None;
            startButton.SetEnabled(match.CanStart);
            if (OnlineRules.Current != null)
            {
                // The others see the mode but only the host can change it.
                modeButton.SetEnabled(match.IsServer && !match.HasStarted);
                string mode = ModeText(OnlineRules.Current.Mode);
                string text = match.IsServer ? $"MODE   < {mode} >" : $"MODE   {mode}";
                if (modeButton.text != text)
                {
                    modeButton.text = text;
                }
            }

            // Everyone picks their own team.
            teamButton.SetEnabled(teams && !match.HasStarted && OnlinePlane.Local != null);
            if (OnlinePlane.Local != null)
            {
                string text = $"YOUR TEAM   < {OnlinePlane.Local.TeamNumber} >";
                if (teamButton.text != text)
                {
                    teamButton.text = text;
                }
            }

            SetText(message, match.HasStarted ? "STARTING..."
                : Time.unscaledTime < copiedUntil ? "CODE COPIED"
                : !match.IsServer ? "WAITING FOR THE HOST TO START"
                : match.CanStart ? "START WHEN EVERYONE IS IN"
                : "GIVE THIS CODE TO YOUR FRIENDS");
        }

        /// <summary>Writes the names of the players, in the order they came in: those of one team, or all of them with 0.</summary>
        private void ListPlayers(VisualElement list, int team = 0)
        {
            players.Clear();
            foreach (OnlinePlane pilot in OnlinePlane.All)
            {
                if (team == 0 || pilot.TeamNumber == team)
                {
                    players.Add(pilot);
                }
            }

            players.Sort((one, other) => one.Number.CompareTo(other.Number));
            bool rivals = team != 0 && OnlinePlane.Local != null && OnlinePlane.Local.TeamNumber != team;
            Resize(list, players.Count, PlayerClass);
            for (int i = 0; i < players.Count; i++)
            {
                var label = (Label)list[i];
                bool me = players[i] == OnlinePlane.Local;
                string role = players[i].IsHostPlayer ? me ? "  (YOU, HOST)" : "  (HOST)" : me ? "  (YOU)" : "";
                SetText(label, players[i].Name + role);
                label.EnableInClassList(PlayerMeClass, me);
                label.EnableInClassList(PlayerRivalClass, rivals);
                label.EnableInClassList(PlayerSmallClass, team != 0 && players.Count > TeamRows);
            }
        }

        private static void SwitchTeam()
        {
            if (OnlinePlane.Local != null)
            {
                OnlinePlane.Local.SwitchTeam();
            }
        }

        private static void ChangeMode(int step)
        {
            if (OnlineRules.Current != null)
            {
                OnlineRules.Current.ChangeMode(step);
            }
        }

        private static string ModeText(OnlineMode mode)
        {
            return mode switch
            {
                OnlineMode.PlayersAgainstAI => "PLAYERS VS AI",
                OnlineMode.Teams => "TEAM BATTLE",
                _ => "FREE FOR ALL",
            };
        }

        private void CopyCode()
        {
            Browser.Copy(OnlineSession.Current != null ? OnlineSession.Current.Code : "");
            copiedUntil = Time.unscaledTime + 2f;
        }

        private void TickWriting(TextEntry entry)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.ctrlKey.isPressed && keyboard.vKey.wasPressedThisFrame)
                {
                    entry.Paste(GUIUtility.systemCopyBuffer);
                    ShowText(entry);
                }
                else if (keyboard.backspaceKey.wasPressedThisFrame)
                {
                    entry.Erase();
                    ShowText(entry);
                }
            }

            Vector2Int direction = Direction(navigate.ReadValue<Vector2>());
            bool repeat = direction == held && Time.unscaledTime >= repeatAt;
            if (direction != Vector2Int.zero && (direction != held || repeat))
            {
                repeatAt = Time.unscaledTime + (repeat ? NextRepeat : FirstRepeat);
                entry.Move(direction.x);
                if (direction.y != 0)
                {
                    entry.Change(-direction.y);
                }

                ShowText(entry);
            }

            held = direction;

            if (!submit.WasPressedThisFrame())
            {
                return;
            }

            if (!entry.IsComplete)
            {
                message.text = $"THE CODE HAS {CodeLength} LETTERS AND NUMBERS";
            }
            else if (step == Step.Code)
            {
                AskName(true);
            }
            else
            {
                GoOnline();
            }
        }

        /// <summary>The way the stick is pushed, only along its stronger axis.</summary>
        private static Vector2Int Direction(Vector2 stick)
        {
            if (Mathf.Abs(stick.y) >= Mathf.Abs(stick.x))
            {
                return Mathf.Abs(stick.y) > StickThreshold ? new Vector2Int(0, stick.y > 0f ? 1 : -1) : Vector2Int.zero;
            }

            return Mathf.Abs(stick.x) > StickThreshold ? new Vector2Int(stick.x > 0f ? 1 : -1, 0) : Vector2Int.zero;
        }

        private void OnTyped(char letter)
        {
            // Ctrl+V is not a V.
            if (Time.unscaledTime >= acceptInputAt && Keyboard.current != null && !Keyboard.current.ctrlKey.isPressed)
            {
                TextEntry entry = step == Step.Name ? nickname : code;
                entry.Type(letter);
                ShowText(entry);
            }
        }

        private void ShowText(TextEntry entry)
        {
            Resize(letterRow, entry.Length, LetterClass);
            for (int i = 0; i < entry.Length; i++)
            {
                var label = (Label)letterRow[i];
                label.text = entry[i].ToString();
                label.EnableInClassList(LetterSmallClass, entry == nickname);
                label.EnableInClassList(LetterSelectedClass, i == entry.Cursor && step != Step.Lobby);
            }
        }

        /// <summary>Leaves that many labels in a row, adding or taking away the last ones.</summary>
        private static void Resize(VisualElement row, int count, string labelClass)
        {
            while (row.childCount > count)
            {
                row.RemoveAt(row.childCount - 1);
            }

            while (row.childCount < count)
            {
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.AddToClassList(labelClass);
                row.Add(label);
            }
        }

        /// <summary>Writes a text only when it is another one, so nothing is laid out again every frame.</summary>
        private static void SetText(Label label, string text)
        {
            if (label.text != text)
            {
                label.text = text;
            }
        }

        /// <summary>Changes what the screen shows and reads only the controls that part needs.</summary>
        private void Show(Step next)
        {
            bool writing = next == Step.Code || next == Step.Name;
            if (Keyboard.current != null)
            {
                Keyboard.current.onTextInput -= OnTyped;
                if (writing)
                {
                    Keyboard.current.onTextInput += OnTyped;
                }
            }

            step = next;
            panel.EnableInClassList(VisibleClass, next != Step.Closed);
            box.EnableInClassList(WritingClass, writing);
            box.EnableInClassList(BusyClass, next == Step.Busy);
            box.EnableInClassList(LobbyClass, next == Step.Lobby);
            hint.text = next switch
            {
                Step.Code => CodeHint,
                Step.Name => NameHint,
                Step.Busy => BusyHint,
                Step.Lobby => LobbyHint,
                _ => ChooseHint,
            };
            menu.Close();
            lobbyMenu.Close();
            held = Vector2Int.zero;
            Enable(navigate, writing);
            Enable(submit, writing);
            Enable(cancel, next != Step.Closed);
        }

        private static void Enable(InputAction action, bool on)
        {
            if (on)
            {
                action.Enable();
            }
            else
            {
                action.Disable();
            }
        }
    }
}
