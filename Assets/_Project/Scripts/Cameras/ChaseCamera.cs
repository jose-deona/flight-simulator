using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Cameras
{
    /// <summary>
    /// Third-person camera that follows a plane from behind.
    /// The camera turns with the plane but a little late, so turns and rolls
    /// can be seen from outside instead of the plane looking glued to the screen.
    /// It does not lag in position: at several hundred km/h any position delay
    /// would leave the plane far ahead of the camera.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ChaseCamera : MonoBehaviour
    {
        [Tooltip("Plane to follow.")]
        [SerializeField] private PlaneController target;

        [Header("Placement")]
        [Tooltip("Camera position relative to the plane, in the plane's axes (x right, y up, z forward).")]
        [SerializeField] private Vector3 offset = new Vector3(0f, 4f, -16f);

        [Tooltip("Distance in front of the plane the camera aims at, in metres.")]
        [SerializeField, Min(0f)] private float lookAhead = 30f;

        [Tooltip("How quickly the camera catches up with the plane's rotation. Higher is stiffer.")]
        [SerializeField, Min(0.1f)] private float rotationSharpness = 5f;

        [Header("Sense of speed")]
        [Tooltip("Field of view when the plane is stopped, in degrees.")]
        [SerializeField, Range(20f, 120f)] private float minFieldOfView = 60f;

        [Tooltip("Field of view at or above the speed below, in degrees. Widening it makes speed feel faster.")]
        [SerializeField, Range(20f, 120f)] private float maxFieldOfView = 78f;

        [Tooltip("Forward speed (m/s) at which the field of view reaches its maximum.")]
        [SerializeField, Min(1f)] private float speedForMaxFieldOfView = 200f;

        [Tooltip("How quickly the field of view follows speed changes.")]
        [SerializeField, Min(0.1f)] private float fieldOfViewSharpness = 2f;

        private Camera cam;

        /// <summary>Rotation the camera is following: the plane's rotation, smoothed over time.</summary>
        private Quaternion followRotation;

        /// <summary>Plane being followed. Changing it moves the camera straight behind the new plane.</summary>
        public PlaneController Target
        {
            get => target;
            set
            {
                target = value;
                SnapToTarget();
            }
        }

        private void Awake()
        {
            cam = GetComponent<Camera>();
        }

        private void Start()
        {
            SnapToTarget();
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            // Frame-rate independent smoothing: the same lag at 30 and at 144 fps.
            float blend = 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime);
            followRotation = Quaternion.Slerp(followRotation, target.transform.rotation, blend);

            PlaceBehindTarget();
            UpdateFieldOfView();
        }

        /// <summary>Widens the view as the plane speeds up, narrows it as it slows down.</summary>
        private void UpdateFieldOfView()
        {
            float speedFraction = Mathf.InverseLerp(0f, speedForMaxFieldOfView, target.ForwardSpeed);
            float wantedFieldOfView = Mathf.Lerp(minFieldOfView, maxFieldOfView, speedFraction);

            float blend = 1f - Mathf.Exp(-fieldOfViewSharpness * Time.deltaTime);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, wantedFieldOfView, blend);
        }

        /// <summary>Puts the camera directly behind the target with no smoothing.</summary>
        private void SnapToTarget()
        {
            if (target == null)
            {
                return;
            }

            followRotation = target.transform.rotation;
            PlaceBehindTarget();
        }

        private void PlaceBehindTarget()
        {
            Vector3 targetPosition = target.transform.position;
            transform.position = targetPosition + followRotation * offset;

            Vector3 lookPoint = targetPosition + followRotation * Vector3.forward * lookAhead;
            transform.rotation = Quaternion.LookRotation(lookPoint - transform.position, followRotation * Vector3.up);
        }
    }
}
