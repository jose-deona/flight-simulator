using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Minimal keyboard pilot used to test the flight model and as a debug fallback.
    /// Fills the PlaneController's input every frame. The PlayStation controller
    /// input replaces it for normal play.
    ///
    /// W / S: nose down / up (like pushing or pulling a stick)
    /// A / D: roll left / right
    /// Q / E: yaw left / right
    /// Left Shift / Left Ctrl: throttle up / down
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class KeyboardPlaneInput : MonoBehaviour
    {
        [Tooltip("How fast the throttle lever moves while Shift or Ctrl is held, in throttle units per second.")]
        [SerializeField, Min(0.01f)] private float throttleChangeRate = 0.5f;

        [Tooltip("Throttle when the scene starts, so the plane can roll down the runway straight away.")]
        [SerializeField, Range(0f, 1f)] private float startThrottle = 0f;

        private PlaneController plane;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            plane.Input.Throttle = startThrottle;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            PlaneInput input = plane.Input;
            input.Pitch = Axis(keyboard.sKey, keyboard.wKey);
            input.Roll = Axis(keyboard.dKey, keyboard.aKey);
            input.Yaw = Axis(keyboard.eKey, keyboard.qKey);

            float throttleDirection = Axis(keyboard.leftShiftKey, keyboard.leftCtrlKey);
            input.Throttle += throttleDirection * throttleChangeRate * Time.deltaTime;
        }

        /// <summary>+1 while the positive key is held, -1 for the negative one, 0 for none or both.</summary>
        private static float Axis(KeyControl positive, KeyControl negative)
        {
            float value = 0f;
            if (positive.isPressed)
            {
                value += 1f;
            }

            if (negative.isPressed)
            {
                value -= 1f;
            }

            return value;
        }
    }
}
