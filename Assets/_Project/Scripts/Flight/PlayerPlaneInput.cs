using UnityEngine;
using UnityEngine.InputSystem;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Human pilot: reads the "Flight" action map of an Input System actions asset
    /// and fills the PlaneController's input every frame.
    /// Works with a PlayStation controller (or any gamepad) and with the keyboard,
    /// because both are bound to the same actions in the asset.
    ///
    /// Gamepad: left stick pitch and roll (push forward for nose down, unless Invert Pitch is on), L1 / R1 yaw,
    /// R2 / L2 throttle up / down, Square gun, Circle missile, Cross flares.
    /// Keyboard: W / S pitch, A / D roll, Q / E yaw, Shift / Ctrl throttle, Space gun, F missile, X flares.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class PlayerPlaneInput : MonoBehaviour
    {
        private const string FlightMapName = "Flight";

        [Tooltip("Actions asset with a \"Flight\" map (Assets/_Project/Input/PlaneControls).")]
        [SerializeField] private InputActionAsset actions;

        [Tooltip("How fast the throttle lever moves with the triggers fully pressed, in throttle units per second.")]
        [SerializeField, Min(0.01f)] private float throttleChangeRate = 0.5f;

        [Tooltip("Throttle when the scene starts, so the plane can roll down the runway straight away.")]
        [SerializeField, Range(0f, 1f)] private float startThrottle = 0f;

        [Tooltip("Off: push the stick (or W) forward to lower the nose, like a real plane. On: push forward to raise it.")]
        [SerializeField] private bool invertPitch = false;

        private PlaneController plane;
        private InputActionMap flightMap;
        private InputAction pitch;
        private InputAction roll;
        private InputAction yaw;
        private InputAction throttle;
        private InputAction fireGun;
        private InputAction fireMissile;
        private InputAction dropFlares;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();

            if (actions == null)
            {
                Debug.LogError($"{name}: PlayerPlaneInput has no actions asset assigned.", this);
                enabled = false;
                return;
            }

            flightMap = actions.FindActionMap(FlightMapName, throwIfNotFound: true);
            pitch = flightMap.FindAction("Pitch", throwIfNotFound: true);
            roll = flightMap.FindAction("Roll", throwIfNotFound: true);
            yaw = flightMap.FindAction("Yaw", throwIfNotFound: true);
            throttle = flightMap.FindAction("Throttle", throwIfNotFound: true);
            fireGun = flightMap.FindAction("FireGun", throwIfNotFound: true);
            fireMissile = flightMap.FindAction("FireMissile", throwIfNotFound: true);
            dropFlares = flightMap.FindAction("Flares", throwIfNotFound: true);

            plane.Input.Throttle = startThrottle;
        }

        private void OnEnable()
        {
            flightMap?.Enable();
        }

        private void OnDisable()
        {
            flightMap?.Disable();

            // Do not leave the stick or the trigger stuck in the last position read.
            if (plane != null)
            {
                plane.Input.ReleaseControls();
            }
        }

        private void Update()
        {
            PlaneInput input = plane.Input;
            float pitchValue = pitch.ReadValue<float>();
            input.Pitch = invertPitch ? -pitchValue : pitchValue;
            input.Roll = roll.ReadValue<float>();
            input.Yaw = yaw.ReadValue<float>();

            // The triggers move the throttle lever instead of setting it, so it stays
            // where it was left when they are released (like the keyboard).
            input.Throttle += throttle.ReadValue<float>() * throttleChangeRate * Time.deltaTime;

            input.FireGun = fireGun.IsPressed();
            input.FireMissile = fireMissile.IsPressed();
            input.DropFlares = dropFlares.IsPressed();
        }
    }
}
