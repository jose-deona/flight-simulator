using FlightSimulator.Cameras;
using FlightSimulator.Game;
using FlightSimulator.Settings;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlightSimulator.XR
{
    /// <summary>
    /// Sits the player in the cockpit with a VR headset on, when the option is on and there is one. If
    /// not, it does nothing and the cameras are the ones of always.
    ///
    /// The headset has to move the camera and so does Cinemachine, so each one gets its own object:
    /// Cinemachine moves a rig, which stays at the pilot's eyes as the plane flies, and the headset moves
    /// the camera inside it, in a <see cref="VrSeat"/>.
    ///
    /// There is only the cockpit view, and nothing moves the head but the player's own neck: a view that
    /// moves by itself makes people sick. R3 (or C), which has no padlock to turn on here, recentres.
    ///
    /// The lives, the messages and the menus go on a <see cref="VrScreen"/>, which moves with the plane:
    /// far away while flying, and close, over the instruments, while the match is paused or has ended.
    /// </summary>
    public class VrCockpit : MonoBehaviour
    {
        /// <summary>What is nearer than this, in metres, is the cockpit, which hides the far screen.</summary>
        private const float CockpitDepth = 5f;

        [Tooltip("The Cinemachine Brain on the main camera.")]
        [SerializeField] private CinemachineBrain brain;

        [SerializeField] private CameraViewSwitcher views;

        [Tooltip("The pilot's head, on the cockpit camera.")]
        [SerializeField] private CockpitHead head;

        [Tooltip("Actions asset with a \"Camera\" map (Assets/_Project/Input/PlaneControls).")]
        [SerializeField] private InputActionAsset actions;

        [Tooltip("The panel all the screens are drawn on (Assets/_Project/UI/HudPanelSettings).")]
        [SerializeField] private PanelSettings panel;

        [Tooltip("Assets/_Project/Shaders/HeadsetScreen.")]
        [SerializeField] private Shader screenShader;

        [Tooltip("Metres to the screen while flying. Far enough for both eyes to see its marks where the planes are.")]
        [SerializeField, Min(1f)] private float flyingDistance = 60f;

        [Tooltip("Metres to the screen in the menus: nearer than the glass of the head-up display, so nothing is in front of it.")]
        [SerializeField, Min(0.3f)] private float menuDistance = 0.6f;

        private MatchManager match;
        private VrScreen screen;

        private void Start()
        {
            if (!GameSettings.VirtualReality)
            {
                VrHeadset.Stop();
                return;
            }

            if (!VrHeadset.TryStart())
            {
                return;
            }

            views.StayInCockpit();
            head.IsWorn = true;
            Transform rig = PutOn(brain.GetComponent<Camera>());
            screen = VrScreen.Open(rig, panel, screenShader);
            PlaceScreen(null);

            // The training scene has no match.
            match = FindAnyObjectByType<MatchManager>();
            if (match != null)
            {
                match.Paused += PlaceScreen;
                match.Resumed += PlaceScreen;
                match.Ended += PlaceScreen;
            }
        }

        private void OnDestroy()
        {
            if (match != null)
            {
                match.Paused -= PlaceScreen;
                match.Resumed -= PlaceScreen;
                match.Ended -= PlaceScreen;
            }
        }

        private void PlaceScreen(MatchManager changed)
        {
            if (changed != null && (changed.IsPaused || changed.HasEnded))
            {
                screen.Place(menuDistance, menuDistance);
            }
            else
            {
                screen.Place(flyingDistance, CockpitDepth);
            }
        }

        private Transform PutOn(Camera view)
        {
            Transform rig = new GameObject("Headset Rig").transform;
            rig.SetParent(transform, false);

            // CockpitHead, which has it for the padlock, turns this action on and off.
            VrSeat.PutOn(view, rig, actions.FindActionMap("Camera", throwIfNotFound: true).FindAction("Padlock", throwIfNotFound: true));

            // From here on Cinemachine does not reach the lens. The headset knows its own field of view,
            // but not how close the cockpit is.
            LensSettings lens = head.GetComponent<CinemachineCamera>().Lens;
            view.nearClipPlane = lens.NearClipPlane;
            view.farClipPlane = lens.FarClipPlane;
            brain.ControlledObject = rig.gameObject;
            return rig;
        }
    }
}
