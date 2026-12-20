using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Vertical list of buttons driven by the controller, the keyboard and the mouse, shared by the
    /// menus (the main menu, the pause menu and the end screen). It is not a component: each menu creates one, adds
    /// its buttons and calls <see cref="Tick"/> from its own Update.
    ///
    /// The selection is kept here instead of in UI Toolkit's focus, so the stick, the d-pad, the
    /// arrows and the mouse all move the same highlight and one press never fires a button twice.
    /// It runs on unscaled time, so it also works while the game is frozen.
    /// </summary>
    public sealed class MenuNavigator : IDisposable
    {
        /// <summary>How far the stick has to be pushed to move the selection one step.</summary>
        private const float StickThreshold = 0.5f;

        private readonly string selectedClass;
        private readonly List<Button> buttons = new List<Button>();
        private readonly List<Action> actions = new List<Action>();

        // What left and right do on each button, or null when they do nothing there.
        private readonly List<Action<int>> adjusts = new List<Action<int>>();

        // The callbacks registered on each button, kept so Clear can take them off again.
        private readonly List<Action> clickHandlers = new List<Action>();
        private readonly List<EventCallback<PointerEnterEvent>> hoverHandlers = new List<EventCallback<PointerEnterEvent>>();
        private readonly InputAction navigate;
        private readonly InputAction submit;

        private int selected;
        private int lastStep;
        private int lastSideStep;
        private float acceptInputAt;

        /// <param name="selectedClass">USS class added to the selected button.</param>
        public MenuNavigator(string selectedClass)
        {
            this.selectedClass = selectedClass;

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

        /// <summary>True between <see cref="Open"/> and <see cref="Close"/>.</summary>
        public bool IsOpen => submit.enabled;

        /// <summary>
        /// True while the select button is held down. A menu that gives the controls back to the game
        /// waits for it to be released, because the same button may also fire or drop flares.
        /// </summary>
        public bool IsSubmitHeld => IsOpen && submit.IsPressed();

        /// <summary>
        /// Adds a button at the bottom of the list, run by <paramref name="action"/> when pressed. When
        /// <paramref name="adjust"/> is given, left and right on that button call it with -1 or +1, for a
        /// setting that changes in place (a volume, an on / off switch).
        /// </summary>
        public void Add(Button button, Action action, Action<int> adjust = null)
        {
            int index = buttons.Count;
            buttons.Add(button);
            actions.Add(action);
            adjusts.Add(adjust);

            // UI Toolkit's own focus would be a second selection next to ours. Clicks go through
            // Press too, so the mouse also waits for the input delay.
            button.focusable = false;
            Action onClick = () => Press(index);
            EventCallback<PointerEnterEvent> onHover = _ => Select(index);
            button.clicked += onClick;
            button.RegisterCallback(onHover);
            clickHandlers.Add(onClick);
            hoverHandlers.Add(onHover);
        }

        /// <summary>
        /// Forgets every button and takes its callbacks off, so a menu that is enabled again with the
        /// same elements can add them again without each click running its action twice.
        /// </summary>
        public void Clear()
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                buttons[i].clicked -= clickHandlers[i];
                buttons[i].UnregisterCallback(hoverHandlers[i]);
            }

            buttons.Clear();
            actions.Clear();
            adjusts.Clear();
            clickHandlers.Clear();
            hoverHandlers.Clear();
            selected = 0;
        }

        /// <summary>
        /// Selects a button (the first one unless <paramref name="startAt"/> says otherwise, skipping
        /// disabled ones) and starts reading the controls. Presses are ignored for
        /// <paramref name="inputDelay"/> seconds, so a button still held from before does not pick
        /// something straight away.
        /// </summary>
        public void Open(float inputDelay, int startAt = 0)
        {
            selected = buttons.Count > 0 ? Mathf.Clamp(startAt, 0, buttons.Count - 1) : 0;
            if (buttons.Count > 0 && !buttons[selected].enabledSelf)
            {
                MoveSelection(1);
            }

            Highlight();
            lastStep = 0;
            lastSideStep = 0;
            acceptInputAt = Time.unscaledTime + inputDelay;
            navigate.Enable();
            submit.Enable();
        }

        /// <summary>Stops reading the controls.</summary>
        public void Close()
        {
            navigate.Disable();
            submit.Disable();
        }

        /// <summary>Reads the controls. Call it every frame from the menu's Update.</summary>
        public void Tick()
        {
            if (!IsOpen || buttons.Count == 0 || Time.unscaledTime < acceptInputAt)
            {
                return;
            }

            // One step per push: the stick has to come back to the middle before it moves again.
            // Only the stronger axis counts, so a diagonal either moves the selection or adjusts
            // the selected button, never both at once.
            Vector2 stick = navigate.ReadValue<Vector2>();
            bool vertical = Mathf.Abs(stick.y) >= Mathf.Abs(stick.x);
            int step = !vertical ? 0 : stick.y > StickThreshold ? -1 : stick.y < -StickThreshold ? 1 : 0;
            if (step != 0 && step != lastStep)
            {
                MoveSelection(step);
            }

            lastStep = step;

            int sideStep = vertical ? 0 : stick.x > StickThreshold ? 1 : stick.x < -StickThreshold ? -1 : 0;
            if (sideStep != 0 && sideStep != lastSideStep)
            {
                adjusts[selected]?.Invoke(sideStep);
            }

            lastSideStep = sideStep;

            if (submit.WasPressedThisFrame())
            {
                Press(selected);
            }
        }

        public void Dispose()
        {
            // Takes the callbacks off the buttons too, so a menu rebuilt on the same elements leaves
            // nothing of this navigator behind.
            Clear();
            navigate.Dispose();
            submit.Dispose();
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
            Highlight();
        }

        private void Highlight()
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                buttons[i].EnableInClassList(selectedClass, i == selected);
            }
        }

        private void Press(int index)
        {
            if (IsOpen && Time.unscaledTime >= acceptInputAt && buttons[index].enabledSelf)
            {
                actions[index]();
            }
        }
    }
}
