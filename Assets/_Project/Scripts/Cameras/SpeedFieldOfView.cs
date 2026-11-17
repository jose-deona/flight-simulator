using FlightSimulator.Flight;
using Unity.Cinemachine;
using UnityEngine;

namespace FlightSimulator.Cameras
{
    /// <summary>
    /// Widens the field of view of a Cinemachine camera as the plane it follows speeds up,
    /// which gives a sense of speed. Following the plane is Cinemachine's job
    /// (CinemachineFollow + CinemachineHardLookAt on the same camera); this script only
    /// drives the lens.
    /// The plane is taken from the camera's Tracking Target, so there is a single place
    /// to set what the camera follows.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public class SpeedFieldOfView : MonoBehaviour
    {
        [Tooltip("Field of view when the plane is stopped, in degrees.")]
        [SerializeField, Range(20f, 120f)] private float minFieldOfView = 60f;

        [Tooltip("Field of view at or above the speed below, in degrees. Never below the minimum.")]
        [SerializeField, Range(20f, 120f)] private float maxFieldOfView = 78f;

        [Tooltip("Forward speed (m/s) at which the field of view reaches its maximum.")]
        [SerializeField, Min(1f)] private float speedForMaxFieldOfView = 200f;

        [Tooltip("How quickly the field of view follows speed changes.")]
        [SerializeField, Min(0.1f)] private float sharpness = 2f;

        private CinemachineCamera cinemachineCamera;

        // Cached so GetComponent only runs when the tracking target changes.
        private Transform trackedTarget;
        private PlaneController plane;

        private void Awake()
        {
            cinemachineCamera = GetComponent<CinemachineCamera>();
            cinemachineCamera.Lens.FieldOfView = minFieldOfView;
        }

        private void LateUpdate()
        {
            PlaneController followed = FollowedPlane();
            if (followed == null)
            {
                return;
            }

            float speedFraction = Mathf.InverseLerp(0f, speedForMaxFieldOfView, followed.ForwardSpeed);
            float wantedFieldOfView = Mathf.Lerp(minFieldOfView, maxFieldOfView, speedFraction);

            // Frame-rate independent smoothing, so speed changes do not make the view jump.
            float blend = 1f - Mathf.Exp(-sharpness * Time.deltaTime);
            cinemachineCamera.Lens.FieldOfView = Mathf.Lerp(cinemachineCamera.Lens.FieldOfView, wantedFieldOfView, blend);
        }

        /// <summary>The PlaneController of the camera's Tracking Target, or null if it has none.</summary>
        private PlaneController FollowedPlane()
        {
            Transform target = cinemachineCamera.Target.TrackingTarget;
            if (target != trackedTarget)
            {
                trackedTarget = target;
                plane = target != null ? target.GetComponentInParent<PlaneController>() : null;
            }

            return plane;
        }

        /// <summary>Keeps the maximum at or above the minimum, so speeding up never narrows the view.</summary>
        private void OnValidate()
        {
            maxFieldOfView = Mathf.Max(maxFieldOfView, minFieldOfView);
        }
    }
}
