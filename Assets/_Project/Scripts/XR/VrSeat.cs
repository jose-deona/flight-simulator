using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace FlightSimulator.XR
{
    /// <summary>
    /// The player's place with a VR headset on. It goes on the object where their eyes should be, facing
    /// forward: the headset moves the camera under it, and between the two there is a seat, which
    /// <see cref="Recentre"/> shifts so that the player, however they are sitting, starts right there.
    /// It does so on its own at the start, and with R3 (or C) at any moment.
    /// </summary>
    public class VrSeat : MonoBehaviour
    {
        /// <summary>Seconds the headset gets to find out where it is before the player's place is fixed.</summary>
        private const float SettleTime = 0.5f;

        private Transform seat;
        private TrackedPoseDriver driver;
        private InputAction recentre;
        private float settling = SettleTime;

        /// <summary>Hands <paramref name="view"/> over to the headset, with the player's eyes at <paramref name="place"/>.</summary>
        /// <param name="recentre">The action that recentres. Whoever owns it turns it on.</param>
        public static VrSeat PutOn(Camera view, Transform place, InputAction recentre)
        {
            var created = place.gameObject.AddComponent<VrSeat>();
            created.recentre = recentre;
            created.seat = new GameObject("Seat").transform;
            created.seat.SetParent(place, false);
            view.transform.SetParent(created.seat, false);
            view.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

            created.driver = view.gameObject.AddComponent<TrackedPoseDriver>();
            created.driver.positionInput = Read("Head Position", "centerEyePosition", "Vector3");
            created.driver.rotationInput = Read("Head Rotation", "centerEyeRotation", "Quaternion");
            created.driver.trackingStateInput = Read("Head Tracking", "trackingState", "Integer");
            return created;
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
            Forget(driver.positionInput.action);
            Forget(driver.rotationInput.action);
            Forget(driver.trackingStateInput.action);
        }

        /// <summary>Takes where the player's head is now as their place, looking forward.</summary>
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

        private static void Forget(InputAction action)
        {
            action.Disable();
            action.Dispose();
        }

        private static InputActionProperty Read(string actionName, string control, string type)
        {
            var action = new InputAction(actionName, InputActionType.Value, "<XRHMD>/" + control, expectedControlType: type);
            action.Enable();
            return new InputActionProperty(action);
        }
    }
}
