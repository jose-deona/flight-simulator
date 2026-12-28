using FlightSimulator.Cameras;
using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// The mark of the easy controls: a ring where the player points, which the plane flies to. Off the screen it
    /// waits at the edge. It shows the same plane as <see cref="FlightHud"/>, and nothing with the other controls.
    /// </summary>
    [RequireComponent(typeof(UIDocument), typeof(FlightHud))]
    public class AimHud : MonoBehaviour
    {
        private const string VisibleClass = "aim-mark--visible";

        /// <summary>Width and height in pixels; must match .aim-mark in FlightHud.uss.</summary>
        private const float Size = 28f;

        [Tooltip("Distance ahead (m) where the mark is drawn. The same as the crosshair's, so that both meet.")]
        [SerializeField, Min(1f)] private float distance = 500f;

        [Tooltip("Pixels between the mark and the edge of the screen when it is off it.")]
        [SerializeField, Min(0f)] private float edgeMargin = 40f;

        [Tooltip("With the camera turned further than this (degrees) from where the player points, looking around, there is no mark.")]
        [SerializeField, Range(0f, 90f)] private float hideAngle = 70f;

        private FlightHud flightHud;
        private VisualElement mark;
        private PlaneController owner;
        private PlayerPlaneInput pilot;

        private void Awake()
        {
            flightHud = GetComponent<FlightHud>();
        }

        private void OnEnable()
        {
            mark = GetComponent<UIDocument>().rootVisualElement?.Q<VisualElement>("aim-mark");
            if (mark == null)
            {
                Debug.LogError($"{name}: AimHud needs the aim-mark element in the UXML.", this);
                enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (owner != flightHud.Plane)
            {
                owner = flightHud.Plane;
                pilot = owner != null ? owner.GetComponent<PlayerPlaneInput>() : null;
            }

            AimControls aim = pilot != null ? pilot.Aim : null;
            Camera view = HudView.Eye;
            bool visible = aim != null && view != null && Vector3.Angle(view.transform.forward, aim.Aim) < hideAngle
                && ScreenMark.PlaceInside(mark, owner.transform.position + aim.Aim * distance, Size, edgeMargin);
            mark.EnableInClassList(VisibleClass, visible);
        }
    }
}
