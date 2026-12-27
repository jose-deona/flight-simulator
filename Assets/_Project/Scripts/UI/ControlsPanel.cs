using System;
using System.Collections.Generic;
using System.Linq;
using FlightSimulator.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Controls screen shared by the main menu and the pause menu. Its layout lives in one template
    /// (ControlsPanel.uxml), placed in both menus with an Instance, so the two cannot drift apart.
    /// The keys in each row are read from the bindings of PlaneControls, so the table follows any
    /// change of the controls; the template only names the rows and keeps a fallback text.
    ///
    /// Like <see cref="MenuNavigator"/>, it is not a component: the menu that owns it creates it with
    /// <see cref="Find"/>, opens it from a button and calls <see cref="Tick"/> instead of its own
    /// navigation while it is open. Back, Circle or Esc close it and hand control back to the menu.
    /// </summary>
    public sealed class ControlsPanel : IDisposable
    {
        private const string PanelName = "controls-panel";
        private const string BackButtonName = "controls-back-button";
        private const string VisibleClass = "controls-panel--visible";
        private const string SelectedClass = "controls-button--selected";
        private const string EasyClass = "controls-panel--easy";
        private const string RowPrefix = "action-";
        private const char ActionSeparator = '+';
        private const string GamepadKeyClass = "controls-key--gamepad";
        private const string KeyboardKeyClass = "controls-key--keyboard";
        private const string GamepadGroup = "Gamepad";
        private const string KeyboardGroup = "Keyboard";

        /// <summary>Shorter names for keys whose display name is long, as they are printed on the keyboard.</summary>
        private static readonly Dictionary<string, string> ShortKeyNames = new Dictionary<string, string>
        {
            { "LEFT SHIFT", "SHIFT" },
            { "ESCAPE", "ESC" },
        };

        /// <summary>
        /// The controller's buttons as they are printed on a PlayStation pad, by their name in the bindings. The Input
        /// System does not know that pad in a browser, and gives that name back as it is.
        /// </summary>
        private static readonly Dictionary<string, string> PlayStationNames = new Dictionary<string, string>
        {
            { "BUTTONSOUTH", "CROSS" },
            { "BUTTONEAST", "CIRCLE" },
            { "BUTTONWEST", "SQUARE" },
            { "BUTTONNORTH", "TRIANGLE" },
            { "LEFTSHOULDER", "L1" },
            { "RIGHTSHOULDER", "R1" },
            { "LEFTTRIGGER", "L2" },
            { "RIGHTTRIGGER", "R2" },
            { "LEFTSTICK", "LEFT STICK" },
            { "RIGHTSTICK", "RIGHT STICK" },
            { "RIGHTSTICKPRESS", "R3" },
            { "START", "OPTIONS" },
        };

        private readonly VisualElement panel;
        private readonly MenuNavigator menu;
        private readonly InputAction cancel;
        private readonly Action closed;

        private ControlsPanel(VisualElement panel, Button back, Action closed)
        {
            this.panel = panel;
            this.closed = closed;

            menu = new MenuNavigator(SelectedClass);
            menu.Add(back, Close);

            cancel = new InputAction("Cancel", InputActionType.Button);
            cancel.AddBinding("<Gamepad>/buttonEast");
            cancel.AddBinding("<Keyboard>/escape");

            Hide();
        }

        /// <summary>True while the screen is showing.</summary>
        public bool IsOpen => cancel.enabled;

        /// <summary>
        /// Finds the controls template under <paramref name="root"/>, or returns null when the menu's
        /// UXML has none, and fills in its keys from <paramref name="actions"/> (PlaneControls). Without
        /// an actions asset the rows keep the text written in the template. <paramref name="closed"/>
        /// runs when the player goes back.
        /// </summary>
        public static ControlsPanel Find(VisualElement root, InputActionAsset actions, Action closed)
        {
            VisualElement panel = root?.Q<VisualElement>(PanelName);
            Button back = panel?.Q<Button>(BackButtonName);
            if (panel == null || back == null)
            {
                return null;
            }

            if (actions != null)
            {
                FillKeys(panel, actions);
            }

            return new ControlsPanel(panel, back, closed);
        }

        /// <summary>Writes the controller and keyboard keys of every row named after an action.</summary>
        private static void FillKeys(VisualElement panel, InputActionAsset actions)
        {
            foreach (VisualElement row in panel.Query<VisualElement>(className: "controls-row").ToList())
            {
                if (row.name == null || !row.name.StartsWith(RowPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                // A row can stand for several actions that do the same, such as the gun on the mouse and on the keyboard.
                string[] names = row.name.Substring(RowPrefix.Length).Split(ActionSeparator);
                InputAction[] found = names.Select(name => actions.FindAction(name)).ToArray();
                if (found.Contains(null))
                {
                    Debug.LogWarning($"ControlsPanel: no action \"{names[Array.IndexOf(found, null)]}\" in {actions.name}; the row keeps its text.");
                    continue;
                }

                SetKeys(row.Q<Label>(className: GamepadKeyClass), found, GamepadGroup);
                SetKeys(row.Q<Label>(className: KeyboardKeyClass), found, KeyboardGroup);
            }
        }

        private static void SetKeys(Label label, InputAction[] actions, string group)
        {
            string keys = string.Join(" / ", actions.Select(action => Keys(action, group)).Where(text => text.Length > 0));
            if (label != null && keys.Length > 0)
            {
                label.text = keys;
            }
        }

        /// <summary>
        /// The keys bound to <paramref name="action"/> in one control scheme, in the order of the
        /// bindings (for an axis, the negative side first), such as "L1 / R1" or "W / S".
        /// </summary>
        public static string Keys(InputAction action, string group)
        {
            var parts = new List<string>();
            foreach (InputBinding binding in action.bindings)
            {
                if (!binding.isComposite && binding.groups != null && binding.groups.Split(';').Contains(group))
                {
                    parts.Add(KeyName(binding.effectivePath, group == GamepadGroup));
                }
            }

            // Four arrow keys read better as one word.
            if (parts.Count > 1 && parts.All(part => part.EndsWith(" ARROW", StringComparison.Ordinal)))
            {
                return "ARROWS";
            }

            return string.Join(" / ", parts);
        }

        /// <summary>
        /// Readable name of one control, in capitals. Controller buttons are named as on a PlayStation
        /// pad (Square, L1, Options), which is the controller the game is made for, and a stick axis
        /// says which way to push it.
        /// </summary>
        private static string KeyName(string path, bool gamepad)
        {
            if (gamepad)
            {
                path = path.Replace("<Gamepad>", "<DualShockGamepad>");
            }

            string axis = "";
            // Only a stick has axes: on the keyboard "/x" is just the X key.
            if (gamepad && path.EndsWith("/x", StringComparison.OrdinalIgnoreCase))
            {
                axis = " LEFT / RIGHT";
                path = path.Substring(0, path.Length - 2);
            }
            else if (gamepad && path.EndsWith("/y", StringComparison.OrdinalIgnoreCase))
            {
                axis = " UP / DOWN";
                path = path.Substring(0, path.Length - 2);
            }

            string name = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice).ToUpperInvariant();
            Dictionary<string, string> printedNames = gamepad ? PlayStationNames : ShortKeyNames;
            return (printedNames.TryGetValue(name, out string printed) ? printed : name) + axis;
        }

        /// <summary>Shows the screen. Presses are ignored for <paramref name="inputDelay"/> seconds.</summary>
        public void Open(float inputDelay)
        {
            panel.EnableInClassList(EasyClass, GameSettings.EasyControls);
            panel.AddToClassList(VisibleClass);
            menu.Open(inputDelay);
            cancel.Enable();
        }

        /// <summary>Hides the screen and hands control back to the menu that opened it.</summary>
        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            Hide();
            closed?.Invoke();
        }

        /// <summary>Hides the screen without telling the menu, for when the menu itself goes away.</summary>
        public void Hide()
        {
            panel.RemoveFromClassList(VisibleClass);
            menu.Close();
            cancel.Disable();
        }

        /// <summary>Reads the controls while the screen is open. Call it instead of the menu's own Tick.</summary>
        public void Tick()
        {
            if (!IsOpen)
            {
                return;
            }

            if (cancel.WasPressedThisFrame())
            {
                Close();
                return;
            }

            menu.Tick();
        }

        public void Dispose()
        {
            menu.Dispose();
            cancel.Dispose();
        }
    }
}
