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
            if (root == null)
            {
                Debug.LogError($"{name}: FlightHud's UIDocument has no Source Asset (FlightHud.uxml) assigned.", this);
                enabled = false;
                return;
            }

            speedValue = Find<Label>(root, "speed-value");
            altitudeValue = Find<Label>(root, "altitude-value");
            throttleValue = Find<Label>(root, "throttle-value");
            throttleFill = Find<VisualElement>(root, "throttle-fill");
            stallWarning = Find<VisualElement>(root, "stall-warning");

            // Fail fast: without this, a renamed element would throw a NullReferenceException every frame.
            if (speedValue == null || altitudeValue == null || throttleValue == null
                || throttleFill == null || stallWarning == null)
            {
                enabled = false;
                return;
            }

            shownSpeed = shownAltitude = shownThrottle = int.MinValue;
        }

        /// <summary>Finds an element of the UXML by name, logging which one is missing if it is not there.</summary>
        private T Find<T>(VisualElement root, string elementName) where T : VisualElement
        {
            T element = root.Q<T>(elementName);
            if (element == null)
            {
                Debug.LogError($"{name}: FlightHud could not find a {typeof(T).Name} named \"{elementName}\" in the UXML.", this);
            }

            return element;
        }

        private void Update()
        {
            if (plane == null)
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
