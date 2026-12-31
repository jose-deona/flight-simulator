using System;
using FlightSimulator.Game;
using FlightSimulator.Settings;
using FlightSimulator.Web;
using FlightSimulator.XR;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Options screen shared by the main menu and the pause menu, from one template
    /// (OptionsPanel.uxml) placed in both with an Instance, like the <see cref="ControlsPanel"/>.
    /// Each row shows one of the <see cref="GameSettings"/>: up and down move between them, left
    /// and right change the selected one, and Cross / Enter or a click changes it too (the volume
    /// goes up a step and wraps round to 0, the difficulty and the graphics to the next level). Every change applies at
    /// once, except the difficulty and the VR headset, which a match reads when it starts: changed from
    /// the pause menu, they say they count from the next mission. The settings are written
    /// to disk when the screen closes. Back, Circle or Esc close it and hand control back to the menu.
    ///
    /// Not a component: the menu that owns it creates it with <see cref="Find"/>, opens it from a
    /// button and calls <see cref="Tick"/> instead of its own navigation while it is open.
    /// </summary>
    public sealed class OptionsPanel : IDisposable
    {
        private const string PanelName = "options-panel";
        private const string VisibleClass = "options-panel--visible";
        private const string SelectedClass = "options-item--selected";
        private const float VolumeStep = 0.1f;

        private readonly VisualElement panel;
        private readonly MenuNavigator menu;
        private readonly InputAction cancel;
        private readonly Action closed;
        private readonly Label volume;
        private readonly Label vibration;
        private readonly Label easyControls;
        private readonly Label invertPitch;
        private readonly Label pauseOnFocusLoss;
        private readonly Label virtualReality;
        private readonly Label difficulty;
        private readonly Label graphics;

        private OptionsPanel(VisualElement panel, Action closed)
        {
            this.panel = panel;
            this.closed = closed;

            volume = panel.Q<Label>("option-volume-value");
            vibration = panel.Q<Label>("option-vibration-value");
            easyControls = panel.Q<Label>("option-easy-controls-value");
            invertPitch = panel.Q<Label>("option-invert-pitch-value");
            pauseOnFocusLoss = panel.Q<Label>("option-pause-on-focus-loss-value");
            virtualReality = panel.Q<Label>("option-vr-value");
            difficulty = panel.Q<Label>("option-difficulty-value");
            graphics = panel.Q<Label>("option-graphics-value");

            menu = new MenuNavigator(SelectedClass);
            menu.Add(panel.Q<Button>("option-difficulty"), () => GameSettings.Difficulty = NextDifficulty(GameSettings.Difficulty), step => GameSettings.Difficulty = StepDifficulty(GameSettings.Difficulty, step));
            menu.Add(panel.Q<Button>("option-easy-controls"), () => GameSettings.EasyControls = !GameSettings.EasyControls, _ => GameSettings.EasyControls = !GameSettings.EasyControls);
            menu.Add(panel.Q<Button>("option-graphics"), () => GameSettings.GraphicsQuality = NextGraphics(GameSettings.GraphicsQuality), step => GameSettings.GraphicsQuality = StepGraphics(GameSettings.GraphicsQuality, step));
            menu.Add(panel.Q<Button>("option-volume"), () => SetVolume(NextVolume(GameSettings.Volume)), step => SetVolume(GameSettings.Volume + step * VolumeStep));
            menu.Add(panel.Q<Button>("option-vibration"), () => GameSettings.Vibration = !GameSettings.Vibration, _ => GameSettings.Vibration = !GameSettings.Vibration);
            menu.Add(panel.Q<Button>("option-invert-pitch"), () => GameSettings.InvertPitch = !GameSettings.InvertPitch, _ => GameSettings.InvertPitch = !GameSettings.InvertPitch);
            menu.Add(panel.Q<Button>("option-pause-on-focus-loss"), () => GameSettings.PauseOnFocusLoss = !GameSettings.PauseOnFocusLoss, _ => GameSettings.PauseOnFocusLoss = !GameSettings.PauseOnFocusLoss);
            Button headset = panel.Q<Button>("option-vr");
            menu.Add(headset, () => GameSettings.VirtualReality = !GameSettings.VirtualReality, _ => GameSettings.VirtualReality = !GameSettings.VirtualReality);
            menu.Add(panel.Q<Button>("options-back-button"), Close);

            // The headset goes through OpenXR, which a web page cannot reach. The menu skips disabled buttons.
            headset.SetEnabled(!Browser.IsPage);
            headset.style.display = Browser.IsPage ? DisplayStyle.None : DisplayStyle.Flex;

            cancel = new InputAction("Cancel", InputActionType.Button);
            cancel.AddBinding("<Gamepad>/buttonEast");
            cancel.AddBinding("<Keyboard>/escape");

            GameSettings.Changed += Refresh;
            VrHeadset.StatusChanged += Refresh;
            Hide();
        }

        /// <summary>True while the screen is showing.</summary>
        public bool IsOpen => cancel.enabled;

        /// <summary>
        /// Finds the options template under <paramref name="root"/>, or returns null when the menu's
        /// UXML has none or a row is missing. <paramref name="closed"/> runs when the player goes back.
        /// </summary>
        public static OptionsPanel Find(VisualElement root, Action closed)
        {
            VisualElement panel = root?.Q<VisualElement>(PanelName);
            string[] needed =
            {
                "option-difficulty", "option-easy-controls", "option-graphics", "option-volume", "option-vibration", "option-invert-pitch", "option-pause-on-focus-loss", "option-vr", "options-back-button",
                "option-difficulty-value", "option-easy-controls-value", "option-graphics-value", "option-volume-value", "option-vibration-value", "option-invert-pitch-value", "option-pause-on-focus-loss-value", "option-vr-value",
            };

            if (panel == null || Array.Exists(needed, elementName => panel.Q(elementName) == null))
            {
                return null;
            }

            return new OptionsPanel(panel, closed);
        }

        /// <summary>
        /// The volume after one press: up a step, and back to 0 after 100 %. Public and static so it
        /// can be checked without Unity.
        /// </summary>
        public static float NextVolume(float current)
        {
            float next = Mathf.Round(current / VolumeStep) * VolumeStep + VolumeStep;
            return next > 1f + VolumeStep * 0.5f ? 0f : Mathf.Min(next, 1f);
        }

        /// <summary>The difficulty after one press: the next level, and back to Easy after Hard.</summary>
        public static Difficulty NextDifficulty(Difficulty current)
        {
            return current >= Difficulty.Hard ? Difficulty.Easy : current + 1;
        }

        /// <summary>The difficulty one step left (-1) or right (+1), stopping at Easy and Hard.</summary>
        public static Difficulty StepDifficulty(Difficulty current, int step)
        {
            return (Difficulty)Mathf.Clamp((int)current + step, (int)Difficulty.Easy, (int)Difficulty.Hard);
        }

        /// <summary>The graphics quality after one press: the next level, and back to Low after High.</summary>
        public static GraphicsQuality NextGraphics(GraphicsQuality current)
        {
            return current >= GraphicsQuality.High ? GraphicsQuality.Low : current + 1;
        }

        /// <summary>The graphics quality one step left (-1) or right (+1), stopping at Low and High.</summary>
        public static GraphicsQuality StepGraphics(GraphicsQuality current, int step)
        {
            return (GraphicsQuality)Mathf.Clamp((int)current + step, (int)GraphicsQuality.Low, (int)GraphicsQuality.High);
        }

        /// <summary>Shows the screen with the first row selected. Presses are ignored for <paramref name="inputDelay"/> seconds.</summary>
        public void Open(float inputDelay)
        {
            Refresh();
            panel.AddToClassList(VisibleClass);
            menu.Open(inputDelay);
            cancel.Enable();
        }

        /// <summary>Hides the screen, writes the settings and hands control back to the menu that opened it.</summary>
        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            Hide();
            GameSettings.Save();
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
            GameSettings.Changed -= Refresh;
            VrHeadset.StatusChanged -= Refresh;
            menu.Dispose();
            cancel.Dispose();
        }

        private static void SetVolume(float value)
        {
            GameSettings.Volume = Mathf.Round(Mathf.Clamp01(value) / VolumeStep) * VolumeStep;
        }

        /// <summary>Writes every value on its row.</summary>
        private void Refresh()
        {
            volume.text = $"{Mathf.RoundToInt(GameSettings.Volume * 100f)} %";
            graphics.text = GameSettings.GraphicsQuality.ToString().ToUpperInvariant();
            vibration.text = OnOff(GameSettings.Vibration);
            easyControls.text = OnOff(GameSettings.EasyControls);
            invertPitch.text = OnOff(GameSettings.InvertPitch);
            pauseOnFocusLoss.text = OnOff(GameSettings.PauseOnFocusLoss);

            // In the pause menu, a difficulty other than the match's waits for the next mission.
            MatchManager match = UnityEngine.Object.FindAnyObjectByType<MatchManager>();
            string level = GameSettings.Difficulty.ToString().ToUpperInvariant();
            difficulty.text = match != null && match.Difficulty != GameSettings.Difficulty ? $"{level} (NEXT MISSION)" : level;
            virtualReality.text = VrText(GameSettings.VirtualReality, VrHeadset.Status, match != null);
        }

        /// <summary>The headset setting, with what the player should know about it: nothing was found, or it has to wait.</summary>
        private static string VrText(bool on, VrStatus status, bool inMatch)
        {
            if (on && status == VrStatus.NotFound)
            {
                return "ON (NONE FOUND)";
            }

            return inMatch && on != (status == VrStatus.Running) ? $"{OnOff(on)} (NEXT MISSION)" : OnOff(on);
        }

        private static string OnOff(bool value) => value ? "ON" : "OFF";
    }
}
