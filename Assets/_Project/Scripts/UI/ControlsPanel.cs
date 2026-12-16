using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Controls screen shared by the main menu and the pause menu. Its layout lives in one template
    /// (ControlsPanel.uxml), placed in both menus with an Instance, so the two cannot drift apart.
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
        /// UXML has none. <paramref name="closed"/> runs when the player goes back.
        /// </summary>
        public static ControlsPanel Find(VisualElement root, Action closed)
        {
            VisualElement panel = root?.Q<VisualElement>(PanelName);
            Button back = panel?.Q<Button>(BackButtonName);
            return panel != null && back != null ? new ControlsPanel(panel, back, closed) : null;
        }

        /// <summary>Shows the screen. Presses are ignored for <paramref name="inputDelay"/> seconds.</summary>
        public void Open(float inputDelay)
        {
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
