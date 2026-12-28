using FlightSimulator.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlightSimulator.XR
{
    /// <summary>
    /// The main menu in a VR headset: on a screen in front of the player, in the dark. The headset goes
    /// on when the menu shows with the option on, or as soon as it is turned on in the Options, and stays
    /// on for the match, so a player who puts it on here does not have to take it off again.
    /// </summary>
    public class VrMenu : MonoBehaviour
    {
        [Tooltip("The camera of the menu scene.")]
        [SerializeField] private Camera view;

        [Tooltip("Actions asset with a \"Camera\" map (Assets/_Project/Input/PlaneControls).")]
        [SerializeField] private InputActionAsset actions;

        [Tooltip("The panel all the screens are drawn on (Assets/_Project/UI/HudPanelSettings).")]
        [SerializeField] private PanelSettings panel;

        [Tooltip("Assets/_Project/Shaders/HeadsetScreen.")]
        [SerializeField] private Shader screenShader;

        [Tooltip("Metres from the player to the menu.")]
        [SerializeField, Min(0.5f)] private float distance = 1.5f;

        private InputAction recentre;
        private Transform place;
        private bool wanted;

        private void Start()
        {
            recentre = actions.FindActionMap("Camera", throwIfNotFound: true).FindAction("Padlock", throwIfNotFound: true);
            GameSettings.Changed += Apply;

            // The option can be turned off in the pause of a match, which leaves the headset on.
            if (!GameSettings.VirtualReality)
            {
                VrHeadset.Stop();
            }

            Apply();
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= Apply;
            recentre?.Disable();
        }

        /// <summary>Follows the option. Any other setting changing does not look for the headset again.</summary>
        private void Apply()
        {
            if (wanted == GameSettings.VirtualReality)
            {
                return;
            }

            wanted = !wanted;
            if (!wanted)
            {
                TakeOff();
            }
            else if (VrHeadset.TryStart())
            {
                PutOn();
            }
        }

        private void PutOn()
        {
            place = new GameObject("Headset Place").transform;
            place.SetPositionAndRotation(view.transform.position, view.transform.rotation);
            recentre.Enable();
            VrSeat.PutOn(view, place, recentre);
            VrScreen.Open(place, panel, screenShader).Place(distance, distance);
        }

        private void TakeOff()
        {
            VrHeadset.Stop();
            if (place == null)
            {
                return;
            }

            // Out of the seat before it goes, back to where it was.
            Destroy(view.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>());
            view.transform.SetParent(null, false);
            view.transform.SetPositionAndRotation(place.position, place.rotation);
            recentre.Disable();
            Destroy(place.gameObject);
            place = null;
        }
    }
}
