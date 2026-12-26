using FlightSimulator.Cameras;
using FlightSimulator.Settings;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace FlightSimulator.XR
{
    /// <summary>
    /// Sits the player in the cockpit with a VR headset on, when the option is on and there is one. If
    /// not, it does nothing and the cameras are the ones of always.
    ///
    /// The headset has to move the camera and so does Cinemachine, so each one gets its own object:
    /// Cinemachine moves a rig, which stays at the pilot's eyes as the plane flies, and the headset moves
    /// the camera inside it. Between the two there is a seat, which <see cref="Recentre"/> shifts so that
    /// the player, however they are sitting, starts at the pilot's eyes and looking at the nose.
    ///
    /// There is only the cockpit view, and nothing moves the head but the player's own neck: a view that
    /// moves by itself makes people sick. R3 (or C), which has no padlock to turn on here, recentres.
    /// </summary>
    public class VrCockpit : MonoBehaviour
    {
        /// <summary>Seconds the headset gets to find out where it is before the player's place is fixed.</summary>
        private const float SettleTime = 0.5f;

        [Tooltip("The Cinemachine Brain on the main camera.")]
        [SerializeField] private CinemachineBrain brain;

        [SerializeField] private CameraViewSwitcher views;

        [Tooltip("The pilot's head, on the cockpit camera.")]
        [SerializeField] private CockpitHead head;

        [Tooltip("Actions asset with a \"Camera\" map (Assets/_Project/Input/PlaneControls).")]
        [SerializeField] private InputActionAsset actions;

        private Transform seat;
        private TrackedPoseDriver driver;
        private InputAction recentre;
        private float settling = SettleTime;

        private void Start()
        {
            if (!GameSettings.VirtualReality || !VrHeadset.TryStart())
            {
                enabled = false;
                return;
            }

            recentre = actions.FindActionMap("Camera", throwIfNotFound: true).FindAction("Padlock", throwIfNotFound: true);
            views.StayInCockpit();
            head.IsWorn = true;
            PutOn(brain.GetComponent<Camera>());
        }

        private void Update()
        {
            // The first positions jump while the headset wakes up, so the place is not taken from just one.
            if (settling > 0f && IsTracked)
            {
                settling -= Time.unscaledDeltaTime;
                Recentre();
            }
            else if (recentre.WasPressedThisFrame())
            {
                Recentre();
            }
        }

        private void OnDestroy()
        {
            if (seat != null)
            {
                VrHeadset.Stop();
            }
        }

        /// <summary>Takes where the player's head is now as the pilot's place, looking at the nose of the plane.</summary>
        public void Recentre()
        {
            // From the headset and not from the camera, which may not have moved yet this frame.
            var headPosition = driver.positionInput.action.ReadValue<Vector3>();
            var headRotation = driver.rotationInput.action.ReadValue<Quaternion>();
            CentreSeat(headPosition, headRotation, out Vector3 position, out Quaternion rotation);
            seat.SetLocalPositionAndRotation(position, rotation);
        }

        /// <summary>
        /// Where the seat has to be for a head at that place in it to end up at the centre and facing
        /// forward. Only the turn to the sides is undone: up is up, or the horizon would be tilted.
        /// </summary>
        public static void CentreSeat(Vector3 headPosition, Quaternion headRotation, out Vector3 position, out Quaternion rotation)
        {
            Vector3 forward = Vector3.ProjectOnPlane(headRotation * Vector3.forward, Vector3.up);
            rotation = forward.sqrMagnitude > 1e-4f
                ? Quaternion.Inverse(Quaternion.LookRotation(forward, Vector3.up))
                : Quaternion.identity;
            position = -(rotation * headPosition);
        }

        private bool IsTracked
        {
            get
            {
                var needed = InputTrackingState.Position | InputTrackingState.Rotation;
                return ((InputTrackingState)driver.trackingStateInput.action.ReadValue<int>() & needed) == needed;
            }
        }

        private void PutOn(Camera view)
        {
            Transform rig = new GameObject("Headset Rig").transform;
            rig.SetParent(transform, false);
            seat = new GameObject("Seat").transform;
            seat.SetParent(rig, false);

            Transform eyes = view.transform;
            eyes.SetParent(seat, false);
            eyes.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

            // From here on Cinemachine does not reach the lens. The headset knows its own field of view,
            // but not how close the cockpit is.
            LensSettings lens = head.GetComponent<CinemachineCamera>().Lens;
            view.nearClipPlane = lens.NearClipPlane;
            view.farClipPlane = lens.FarClipPlane;
            brain.ControlledObject = rig.gameObject;

            driver = view.gameObject.AddComponent<TrackedPoseDriver>();
            driver.positionInput = Read("Head Position", "centerEyePosition", "Vector3");
            driver.rotationInput = Read("Head Rotation", "centerEyeRotation", "Quaternion");
            driver.trackingStateInput = Read("Head Tracking", "trackingState", "Integer");
        }

        private static InputActionProperty Read(string actionName, string control, string type)
        {
            var action = new InputAction(actionName, InputActionType.Value, "<XRHMD>/" + control, expectedControlType: type);
            action.Enable();
            return new InputActionProperty(action);
        }
    }
}
