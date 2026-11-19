using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlightSimulator.Cameras
{
    /// <summary>
    /// Lets the player look around the plane with the right stick (or the arrow keys).
    /// The stick position is the view direction: pushed fully left the camera turns
    /// <see cref="maxYawAngle"/> degrees to the left, and when it is released the camera
    /// goes back behind the plane.
    ///
    /// It works by putting a pivot on the plane and making it the Cinemachine camera's
    /// Tracking Target. This script only rotates the pivot; Cinemachine keeps doing the
    /// following, so the camera orbits the plane with the same offset and damping.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public class CameraLook : MonoBehaviour
    {
        private const string CameraMapName = "Camera";

        [Tooltip("Actions asset with a \"Camera\" map (Assets/_Project/Input/PlaneControls).")]
        [SerializeField] private InputActionAsset actions;

        [Tooltip("How far the view turns left or right with the stick fully pushed, in degrees.")]
        [SerializeField, Range(0f, 180f)] private float maxYawAngle = 150f;

        [Tooltip("How far the view turns up or down with the stick fully pushed, in degrees.")]
        [SerializeField, Range(0f, 89f)] private float maxPitchAngle = 60f;

        [Tooltip("How quickly the view follows the stick and returns behind the plane.")]
        [SerializeField, Min(0.1f)] private float sharpness = 6f;

        private CinemachineCamera cinemachineCamera;
        private InputAction look;
        private Transform pivot;

        // x = yaw (positive to the right), y = pitch (positive up), in degrees.
        private Vector2 currentAngles;

        private void Awake()
        {
            cinemachineCamera = GetComponent<CinemachineCamera>();

            if (actions == null)
            {
                Debug.LogError($"{name}: CameraLook has no actions asset assigned.", this);
                enabled = false;
                return;
            }

            InputActionMap cameraMap = actions.FindActionMap(CameraMapName, throwIfNotFound: true);
            look = cameraMap.FindAction("Look", throwIfNotFound: true);
        }

        private void Start()
        {
            Transform plane = cinemachineCamera.Target.TrackingTarget;
            if (plane == null)
            {
                Debug.LogError($"{name}: CameraLook needs the plane as the camera's Tracking Target.", this);
                enabled = false;
                return;
            }

            // The camera follows the pivot instead of the plane, so turning the pivot turns the view.
            pivot = new GameObject("CameraLookPivot").transform;
            pivot.SetParent(plane, worldPositionStays: false);
            cinemachineCamera.Target.TrackingTarget = pivot;
        }

        private void OnEnable()
        {
            // Only this component's action: the Camera map is shared with CameraViewSwitcher,
            // and enabling or disabling the whole map here would switch its action too.
            look?.Enable();
        }

        private void OnDisable()
        {
            look?.Disable();
        }

        // Update rather than LateUpdate, so the pivot is already turned when Cinemachine
        // moves the camera in LateUpdate.
        private void Update()
        {
            if (pivot == null)
            {
                return;
            }

            // Only look around while this camera is on screen (or blending in). When another
            // camera is live, such as the cockpit view, the stick is ignored and the view eases
            // back behind the plane, so switching back does not start already turned.
            Vector2 stick = cinemachineCamera.IsLive ? look.ReadValue<Vector2>() : Vector2.zero;
            Vector2 wantedAngles = new Vector2(stick.x * maxYawAngle, stick.y * maxPitchAngle);

            // Frame-rate independent smoothing, so the view does not jump when the stick moves.
            float blend = 1f - Mathf.Exp(-sharpness * Time.deltaTime);
            currentAngles = Vector2.Lerp(currentAngles, wantedAngles, blend);

            // Unity's X rotation is positive downwards, so looking up is a negative angle.
            pivot.localRotation = Quaternion.Euler(-currentAngles.y, currentAngles.x, 0f);
        }

        private void OnDestroy()
        {
            if (pivot != null)
            {
                Destroy(pivot.gameObject);
            }
        }
    }
}
