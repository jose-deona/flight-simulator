using FlightSimulator.Settings;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEngine;

namespace FlightSimulator.Cameras
{
    /// <summary>
    /// Keeps the horizon of the chase view level with the easy controls: the plane leans into its turns and the
    /// world stays the right way up, which is easier to follow, and the mouse moves the aim along it. With the
    /// other controls the view rolls with the plane.
    /// </summary>
    [RequireComponent(typeof(CinemachineFollow))]
    public class ChaseHorizon : MonoBehaviour
    {
        private CinemachineFollow follow;

        private void Awake()
        {
            follow = GetComponent<CinemachineFollow>();
        }

        private void OnEnable()
        {
            GameSettings.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            GameSettings.Changed -= Apply;
        }

        private void Apply()
        {
            follow.TrackerSettings.BindingMode = GameSettings.EasyControls ? BindingMode.LockToTargetNoRoll : BindingMode.LockToTarget;
        }
    }
}
