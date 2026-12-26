using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlightSimulator.Cameras
{
    /// <summary>
    /// Switches between the chase camera and the cockpit camera with Triangle (or V).
    /// It only changes which Cinemachine camera has the higher priority; the
    /// CinemachineBrain on the main camera does the blend between them.
    ///
    /// The plane is set once, as the chase camera's Tracking Target, and copied to the
    /// cockpit camera here, so there is a single place to set what the cameras follow.
    /// </summary>
    public class CameraViewSwitcher : MonoBehaviour
    {
        private const string CameraMapName = "Camera";

        /// <summary>Priority of the camera in use; the other one is left below it.</summary>
        private const int ActivePriority = 10;

        [Tooltip("Actions asset with a \"Camera\" map (Assets/_Project/Input/PlaneControls).")]
        [SerializeField] private InputActionAsset actions;

        [Tooltip("Third-person camera behind the plane. Its Tracking Target is the plane.")]
        [SerializeField] private CinemachineCamera chaseCamera;

        [Tooltip("First-person camera at the pilot's position.")]
        [SerializeField] private CinemachineCamera cockpitCamera;

        [Tooltip("Start the scene in the cockpit instead of behind the plane.")]
        [SerializeField] private bool startInCockpit = false;

        private InputAction switchView;
        private bool inCockpit;
        private bool stayInCockpit;

        /// <summary>True while the cockpit camera is the one in use.</summary>
        public bool InCockpit => inCockpit;

        /// <summary>
        /// Raised when the view changes, with true for the cockpit. The view is already set in
        /// Awake, so whoever subscribes later should read <see cref="InCockpit"/> first.
        /// </summary>
        public event Action<bool> ViewChanged;

        private void Awake()
        {
            if (actions == null || chaseCamera == null || cockpitCamera == null)
            {
                Debug.LogError($"{name}: CameraViewSwitcher needs the actions asset and both cameras assigned.", this);
                enabled = false;
                return;
            }

            InputActionMap cameraMap = actions.FindActionMap(CameraMapName, throwIfNotFound: true);
            switchView = cameraMap.FindAction("SwitchView", throwIfNotFound: true);

            // Awake runs before CameraLook.Start swaps the chase target for its pivot,
            // so this is still the plane itself.
            cockpitCamera.Target.TrackingTarget = chaseCamera.Target.TrackingTarget;

            SetView(startInCockpit);
        }

        private void OnEnable()
        {
            if (switchView == null)
            {
                return;
            }

            // Only this component's action: the Camera map is shared with CameraLook.
            switchView.performed += OnSwitchView;
            switchView.Enable();
        }

        private void OnDisable()
        {
            if (switchView == null)
            {
                return;
            }

            switchView.performed -= OnSwitchView;
            switchView.Disable();
        }

        /// <summary>Goes into the cockpit and leaves the button without effect: with a VR headset there is no other view.</summary>
        public void StayInCockpit()
        {
            stayInCockpit = true;
            SetView(true);
        }

        private void OnSwitchView(InputAction.CallbackContext context)
        {
            if (!stayInCockpit)
            {
                SetView(!inCockpit);
            }
        }

        private void SetView(bool cockpit)
        {
            inCockpit = cockpit;
            chaseCamera.Priority = cockpit ? 0 : ActivePriority;
            cockpitCamera.Priority = cockpit ? ActivePriority : 0;
            ViewChanged?.Invoke(cockpit);
        }
    }
}
