using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Shows the plane's speed, altitude, heading, angle of attack and throttle on screen, a warning while it is stalled
    /// and a CRASHED message once it has crashed.
    /// The layout and style live in FlightHud.uxml / FlightHud.uss (assigned to the
    /// UIDocument); this class only finds the elements by name and fills them in.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class FlightHud : MonoBehaviour
    {
        private const float MetresPerSecondToKmPerHour = 3.6f;
        private const string StallWarningVisibleClass = "stall-warning--visible";
        private const string CrashMessageVisibleClass = "crash-message--visible";

        [Tooltip("Plane whose data is shown.")]
        [SerializeField] private PlaneController plane;

        private Label speedValue;
        private Label altitudeValue;
        private Label headingValue;
        private Label angleOfAttackValue;
        private Label throttleValue;
        private VisualElement throttleFill;
        private VisualElement stallWarning;
        private VisualElement crashMessage;

        // PlaneCrash of the shown plane, looked up again only when the plane changes. Null if it has none.
        private PlaneController crashOwner;
        private PlaneCrash crash;

        // Last values written, so the labels are only rebuilt when the number changes.
        private int shownSpeed = int.MinValue;
        private int shownAltitude = int.MinValue;
        private int shownHeading = int.MinValue;
        private int shownAngleOfAttack = int.MinValue;
        private int shownThrottle = int.MinValue;
        private bool shownBrake;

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
            headingValue = Find<Label>(root, "heading-value");
            angleOfAttackValue = Find<Label>(root, "aoa-value");
            throttleValue = Find<Label>(root, "throttle-value");
            throttleFill = Find<VisualElement>(root, "throttle-fill");
            stallWarning = Find<VisualElement>(root, "stall-warning");
            crashMessage = Find<VisualElement>(root, "crash-message");

            // Fail fast: without this, a renamed element would throw a NullReferenceException every frame.
            if (speedValue == null || altitudeValue == null || headingValue == null || angleOfAttackValue == null
                || throttleValue == null
                || throttleFill == null || stallWarning == null || crashMessage == null)
            {
                enabled = false;
                return;
            }

            shownSpeed = shownAltitude = shownHeading = shownAngleOfAttack = shownThrottle = int.MinValue;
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

            // 360 reads as 000, like a compass.
            int heading = Mathf.RoundToInt(plane.Heading) % 360;
            if (heading != shownHeading)
            {
                shownHeading = heading;
                headingValue.text = heading.ToString("000");
            }

            // Meaningless while sitting still on the ground, where there is no airflow.
            int angleOfAttack = plane.IsGrounded ? 0 : Mathf.RoundToInt(plane.AngleOfAttack);
            if (angleOfAttack != shownAngleOfAttack)
            {
                shownAngleOfAttack = angleOfAttack;
                angleOfAttackValue.text = angleOfAttack.ToString();
            }

            int throttle = Mathf.RoundToInt(plane.Input.Throttle * 100f);
            bool brake = plane.Input.AirBrake > 0f;
            if (throttle != shownThrottle || brake != shownBrake)
            {
                shownThrottle = throttle;
                shownBrake = brake;
                throttleValue.text = brake ? "BRK" : $"{throttle}%";
                throttleFill.style.width = Length.Percent(throttle);
            }

            // The style sheet shows each message while it has its class.
            bool crashed = HasCrashed();
            crashMessage.EnableInClassList(CrashMessageVisibleClass, crashed);
            stallWarning.EnableInClassList(StallWarningVisibleClass, plane.IsStalled && !crashed);
        }

        /// <summary>True once the shown plane has crashed. Planes without a PlaneCrash never do.</summary>
        private bool HasCrashed()
        {
            if (crashOwner != plane)
            {
                crashOwner = plane;
                crash = plane.GetComponent<PlaneCrash>();
            }

            return crash != null && crash.HasCrashed;
        }
    }
}
