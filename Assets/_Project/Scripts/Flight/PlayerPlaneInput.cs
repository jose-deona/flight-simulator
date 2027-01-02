using FlightSimulator.Settings;
using FlightSimulator.Web;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Human pilot: fills the PlaneController's input every frame from an Input System actions asset.
    /// Works with a PlayStation controller (or any gamepad) and with the keyboard and the mouse,
    /// because they are bound to the same actions in the asset.
    ///
    /// What the stick means depends on the Options. With Easy controls on, the player points and the plane
    /// flies there (<see cref="AimControls"/>); with them off, the stick is that of a plane (<see cref="DirectControls"/>).
    ///
    /// Gamepad: left stick to fly, L1 / R1 yaw, R2 / L2 throttle up / down, Square gun, Circle missile, Cross flares.
    /// Keyboard: W / S and A / D to fly, Q / E yaw, Shift / Z throttle, Space gun, F missile, X flares.
    /// Mouse, with Easy controls: move it to point, left button gun, right button missile.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class PlayerPlaneInput : MonoBehaviour, IRespawnable
    {
        [Tooltip("Actions asset with the \"Flight\" and \"Aim\" maps (Assets/_Project/Input/PlaneControls).")]
        [SerializeField] private InputActionAsset actions;

        [Tooltip("How fast the throttle lever moves with the triggers fully pressed, in throttle units per second.")]
        [SerializeField, Min(0.01f)] private float throttleChangeRate = 0.5f;

        [Tooltip("Throttle when the scene starts, so the plane can roll down the runway straight away.")]
        [SerializeField, Range(0f, 1f)] private float startThrottle = 0f;

        [Tooltip("How the easy controls fly.")]
        [SerializeField] private AimSettings easyControls = new AimSettings();

        private PlaneController plane;
        private FlightActions controls;
        private DirectControls direct;
        private AimControls aim;
        private IControlScheme scheme;

        /// <summary>The easy controls while they are flying the plane, or null.</summary>
        public AimControls Aim => isActiveAndEnabled && scheme == aim && aim != null && aim.IsPointing ? aim : null;

        /// <summary>The runway where the easy controls land the plane by themselves, or null.</summary>
        public City.Runway Runway { get; set; }

        /// <summary>True when the browser has given the mouse back to the player, as it does with Esc, so nobody is flying the plane. Always false out of one.</summary>
        public bool HasLostMouse => Browser.IsPage && isActiveAndEnabled && controls != null && scheme == aim && Cursor.lockState != CursorLockMode.Locked;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();

            if (actions == null)
            {
                Debug.LogError($"{name}: PlayerPlaneInput has no actions asset assigned.", this);
                enabled = false;
                return;
            }

            controls = new FlightActions(actions);
            direct = new DirectControls(controls, throttleChangeRate);
            aim = new AimControls(plane, controls, easyControls, direct);
            plane.Input.Throttle = startThrottle;
        }

        private void OnEnable()
        {
            if (controls != null)
            {
                PickScheme();
                GameSettings.Changed += PickScheme;
            }
        }

        private void OnDisable()
        {
            GameSettings.Changed -= PickScheme;
            controls?.Disable();
            Cursor.lockState = CursorLockMode.None;

            // Do not leave the stick or the trigger stuck in the last position read.
            if (plane != null)
            {
                plane.Input.ReleaseControls();
            }
        }

        private void Update()
        {
            aim.Runway = Runway;
            scheme.Fly(plane.Input, Time.deltaTime);

            if (Browser.IsPage && scheme == aim && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                Browser.AskForMouseAgain();
            }
        }

        public void OnRespawn()
        {
            scheme?.Reset();
        }

        /// <summary>Takes the controls the Options ask for. The mouse flies the plane only with the easy ones, and then its cursor hides.</summary>
        private void PickScheme()
        {
            bool easy = GameSettings.EasyControls;
            IControlScheme wanted = easy ? aim : direct;
            if (scheme != wanted)
            {
                scheme = wanted;
                scheme.Reset();
            }

            controls.Enable(easy);
            Cursor.lockState = easy ? CursorLockMode.Locked : CursorLockMode.None;
        }
    }
}
