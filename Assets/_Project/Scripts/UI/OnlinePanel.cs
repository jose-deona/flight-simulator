using System;
using System.Threading.Tasks;
using FlightSimulator.Online;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Online screen of the main menu, from its own template (OnlinePanel.uxml). Create game opens a new
    /// one; Join game asks for the code of a friend's, typed, pasted with Ctrl+V or chosen with the
    /// controller, up and down for the letter and left and right for the place (<see cref="CodeEntry"/>).
    /// While it connects it says so and can be cancelled, and when something fails it says what.
    ///
    /// Not a component: like the <see cref="OptionsPanel"/>, the menu creates it with <see cref="Find"/>,
    /// opens it from a button and calls <see cref="Tick"/> while it is open.
    /// </summary>
    public sealed class OnlinePanel : IDisposable
    {
        private const string PanelName = "online-panel";
        private const string VisibleClass = "online-panel--visible";
        private const string CodeClass = "online-box--code";
        private const string BusyClass = "online-box--busy";
        private const string SelectedClass = "online-button--selected";
        private const string LetterClass = "online-letter";
        private const string LetterSelectedClass = "online-letter--selected";
        private const string ChooseHint = "STICK / ARROWS: MOVE      CROSS / ENTER: SELECT      CIRCLE / ESC: BACK";
        private const string CodeHint = "TYPE IT, PASTE IT WITH CTRL+V, OR USE THE STICK      CROSS / ENTER: JOIN      CIRCLE / ESC: BACK";
        private const string BusyHint = "CIRCLE / ESC: CANCEL";

        /// <summary>How far the stick has to be pushed to count.</summary>
        private const float StickThreshold = 0.5f;

        /// <summary>Seconds a direction is held before it repeats, and between repeats, to go through the letters quickly.</summary>
        private const float FirstRepeat = 0.4f;
        private const float NextRepeat = 0.09f;

        private enum Step
        {
            Closed,
            Choose,
            Code,
            Busy,
        }

        private readonly VisualElement panel;
        private readonly VisualElement box;
        private readonly Label message;
        private readonly Label hint;
        private readonly Label[] letters = new Label[CodeEntry.Length];
        private readonly CodeEntry code = new CodeEntry();
        private readonly MenuNavigator menu;
        private readonly InputAction navigate;
        private readonly InputAction submit;
        private readonly InputAction cancel;
        private readonly OnlineSession sessionPrefab;
        private readonly Action closed;

        private Step step;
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

            VisualElement row = panel.Q<VisualElement>("online-letters");
            row.Clear();
            for (int i = 0; i < letters.Length; i++)
            {
                letters[i] = new Label { pickingMode = PickingMode.Ignore };
                letters[i].AddToClassList(LetterClass);
                row.Add(letters[i]);
            }

            menu = new MenuNavigator(SelectedClass);
            menu.Add(panel.Q<Button>("online-create-button"), Create);
            menu.Add(panel.Q<Button>("online-join-button"), AskCode);
            menu.Add(panel.Q<Button>("online-back-button"), Close);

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
                TickCode();
            }
        }

        public void Dispose()
        {
            Show(Step.Closed);
            menu.Dispose();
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
                case Step.Busy:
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

        private void AskCode()
        {
            Show(Step.Code);
            message.text = "CODE OF THE GAME";
            code.Clear();
            ShowCode();
        }

        private void Create()
        {
            Connect("CREATING THE GAME...", () => OnlineSession.HostAsync(sessionPrefab));
        }

        private void Join()
        {
            string text = code.Text;
            Connect("JOINING THE GAME...", () => OnlineSession.JoinAsync(sessionPrefab, text));
        }

        /// <summary>Goes online. When it works the city loads and this screen goes away with the menu.</summary>
        private async void Connect(string text, Func<Task> connect)
        {
            int thisAttempt = ++attempt;
            Show(Step.Busy);
            message.text = text;
            try
            {
                await connect();
            }
            catch (Exception failure)
            {
                if (failure is not OnlineException || failure.InnerException != null)
                {
                    Debug.LogWarning($"Could not go online: {failure.InnerException ?? failure}");
                }

                if (thisAttempt == attempt && step == Step.Busy)
                {
                    Choose(failure is OnlineException ? failure.Message : "SOMETHING WENT WRONG. TRY AGAIN", 0f);
                }
            }
        }

        private void TickCode()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.ctrlKey.isPressed && keyboard.vKey.wasPressedThisFrame)
                {
                    code.Paste(GUIUtility.systemCopyBuffer);
                    ShowCode();
                }
                else if (keyboard.backspaceKey.wasPressedThisFrame)
                {
                    code.Erase();
                    ShowCode();
                }
            }

            Vector2Int direction = Direction(navigate.ReadValue<Vector2>());
            bool repeat = direction == held && Time.unscaledTime >= repeatAt;
            if (direction != Vector2Int.zero && (direction != held || repeat))
            {
                repeatAt = Time.unscaledTime + (repeat ? NextRepeat : FirstRepeat);
                code.Move(direction.x);
                if (direction.y != 0)
                {
                    code.Change(-direction.y);
                }

                ShowCode();
            }

            held = direction;

            if (submit.WasPressedThisFrame())
            {
                if (code.IsComplete)
                {
                    Join();
                }
                else
                {
                    message.text = $"THE CODE HAS {CodeEntry.Length} LETTERS AND NUMBERS";
                }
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
                code.Type(letter);
                ShowCode();
            }
        }

        private void ShowCode()
        {
            for (int i = 0; i < letters.Length; i++)
            {
                letters[i].text = code[i].ToString();
                letters[i].EnableInClassList(LetterSelectedClass, i == code.Cursor);
            }
        }

        /// <summary>Changes what the screen shows and reads only the controls that part needs.</summary>
        private void Show(Step next)
        {
            if (Keyboard.current != null)
            {
                Keyboard.current.onTextInput -= OnTyped;
                if (next == Step.Code)
                {
                    Keyboard.current.onTextInput += OnTyped;
                }
            }

            step = next;
            panel.EnableInClassList(VisibleClass, next != Step.Closed);
            box.EnableInClassList(CodeClass, next == Step.Code);
            box.EnableInClassList(BusyClass, next == Step.Busy);
            hint.text = next == Step.Code ? CodeHint : next == Step.Busy ? BusyHint : ChooseHint;
            menu.Close();
            held = Vector2Int.zero;
            Enable(navigate, next == Step.Code);
            Enable(submit, next == Step.Code);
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
