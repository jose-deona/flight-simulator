using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Shows the plane's speed, altitude and throttle on screen, and a warning while it is stalled.
    /// The layout and style live in FlightHud.uxml / FlightHud.uss (assigned to the
    /// UIDocument); this class only finds the elements by name and fills them in.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class FlightHud : MonoBehaviour
    {
        private const float MetresPerSecondToKmPerHour = 3.6f;
        private const string StallWarningVisibleClass = "stall-warning--visible";

        [Tooltip("Plane whose data is shown.")]
        [SerializeField] private PlaneController plane;

        private Label speedValue;
        private Label altitudeValue;
        private Label throttleValue;
        private VisualElement throttleFill;
        private VisualElement stallWarning;

        // Last values written, so the labels are only rebuilt when the number changes.
        private int shownSpeed = int.MinValue;
        private int shownAltitude = int.MinValue;
        private int shownThrottle = int.MinValue;

        public PlaneController Plane
        {
            get => plane;
            set => plane = value;
        }

        // The UIDocument rebuilds its visual tree when enabled, so look the elements up here.
        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            speedValue = root.Q<Label>("speed-value");
            altitudeValue = root.Q<Label>("altitude-value");
            throttleValue = root.Q<Label>("throttle-value");
            throttleFill = root.Q<VisualElement>("throttle-fill");
            stallWarning = root.Q<VisualElement>("stall-warning");

            shownSpeed = shownAltitude = shownThrottle = int.MinValue;
        }

        private void Update()
        {
            if (plane == null || speedValue == null)
            {
                return;
            }

            int speed = Mathf.RoundToInt(plane.ForwardSpeed * MetresPerSecondToKmPerHour);
            if (speed != shownSpeed)
            {
                shownSpeed = speed;
                speedValue.text = speed.ToString();
            }

            int altitude = Mathf.RoundToInt(plane.Altitude);
            if (altitude != shownAltitude)
            {
                shownAltitude = altitude;
                altitudeValue.text = altitude.ToString();
            }

            int throttle = Mathf.RoundToInt(plane.Input.Throttle * 100f);
            if (throttle != shownThrottle)
            {
                shownThrottle = throttle;
                throttleValue.text = $"{throttle}%";
                throttleFill.style.width = Length.Percent(throttle);
            }

            // The style sheet shows the warning while it has this class.
            stallWarning.EnableInClassList(StallWarningVisibleClass, plane.IsStalled);
        }
    }
}
