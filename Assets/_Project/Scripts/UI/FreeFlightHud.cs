using FlightSimulator.Flight;
using FlightSimulator.Game;
using FlightSimulator.Modes;
using FlightSimulator.Settings;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// What a free flight adds to the HUD: the landing gear, the best landing, where the way down starts, one line with
    /// what to do next, for whoever has never flown, and the mark of each landing. The parts about the combat go away.
    /// It shows the same plane as <see cref="FlightHud"/>, and nothing in the other modes.
    /// </summary>
    [RequireComponent(typeof(UIDocument), typeof(FlightHud))]
    public class FreeFlightHud : MonoBehaviour
    {
        private const string FreeFlightClass = "hud--free-flight";
        private const string MarkVisibleClass = "way-mark--visible";

        /// <summary>Width and height in pixels; must match .way-mark in FlightHud.uss.</summary>
        private const float MarkSize = 160f;
        private const float EdgeMargin = 90f;

        /// <summary>The same at the bottom, where the minimap is.</summary>
        private const float BottomMargin = 320f;

        /// <summary>Distance of the mark along the way down, in metres: where to join it.</summary>
        private const float JoinDistance = 3000f;

        /// <summary>Speeds, in m/s, to lift the nose and over which it is coming in too fast.</summary>
        private const float RotateSpeed = 55f;
        private const float TooFast = LandingApproach.Speed * 1.35f;

        /// <summary>Height of the wheels, in metres, over which the gear can go up, and under which to level off.</summary>
        private const float GearUpHeight = 50f;
        private const float FlareHeight = 14f;

        [Tooltip("Seconds the mark of a landing stays on the screen.")]
        [SerializeField, Min(1f)] private float reportTime = 9f;

        private FlightHud flightHud;
        private VisualElement hud;
        private VisualElement wayMark;
        private Label wayDistance;
        private Label gearValue;
        private Label bestValue;
        private Label hint;
        private Label report;

        private PlaneController owner;
        private FreeFlight flight;
        private PlayerPlaneInput pilot;
        private float reportUntil;

        private void Awake()
        {
            flightHud = GetComponent<FlightHud>();
        }

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            hud = root?.Q<VisualElement>("hud");
            wayMark = root?.Q<VisualElement>("way-mark");
            wayDistance = root?.Q<Label>("way-distance");
            gearValue = root?.Q<Label>("gear-value");
            bestValue = root?.Q<Label>("best-landing-value");
            hint = root?.Q<Label>("flight-hint");
            report = root?.Q<Label>("landing-report");

            // Fail fast, like the other HUD parts: a renamed element would otherwise throw every frame.
            if (hud == null || wayMark == null || wayDistance == null || gearValue == null || bestValue == null || hint == null || report == null)
            {
                Debug.LogError($"{name}: FreeFlightHud needs the hud, way-mark, way-distance, gear-value, best-landing-value, flight-hint and landing-report elements in the UXML.", this);
                enabled = false;
                return;
            }

            owner = null;
            Forget();
        }

        private void OnDisable()
        {
            Forget();
        }

        private void LateUpdate()
        {
            if (owner != flightHud.Plane)
            {
                Forget();
                owner = flightHud.Plane;
                flight = owner != null ? owner.GetComponent<FreeFlight>() : null;
                if (flight != null)
                {
                    pilot = owner.GetComponent<PlayerPlaneInput>();
                    flight.Judge.Landed += ShowReport;
                }

                hud.EnableInClassList(FreeFlightClass, flight != null);
            }

            if (flight == null)
            {
                return;
            }

            bool isFlying = owner.enabled && !owner.IsGrounded;
            gearValue.text = flight.Gear.Extension >= 1f ? "DOWN" : flight.Gear.Extension <= 0f ? "UP" : "...";
            bestValue.text = flight.Judge.Best > 0 ? flight.Judge.Best.ToString() : "-";

            Vector3 join = flight.WayDown.PathPoint(JoinDistance);
            bool isMarked = isFlying && !flight.IsComingIn && owner.Altitude > GearUpHeight;
            wayMark.EnableInClassList(MarkVisibleClass, isMarked);
            if (isMarked)
            {
                MarkWayDown(join);
            }

            if (Time.time >= reportUntil || owner.Input.Throttle > 0.5f)
            {
                report.text = "";
                hint.text = owner.enabled ? Hint(isFlying) : "";
            }
        }

        /// <summary>Marks where the way down starts. Behind the plane it goes to a side, with an arrow to turn that way.</summary>
        private void MarkWayDown(Vector3 join)
        {
            Vector3 towards = join - owner.transform.position;
            string distance = (towards.magnitude / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km";
            if (!ScreenMark.PlaceInside(wayMark, join, MarkSize, EdgeMargin, BottomMargin))
            {
                Vector3 level = Vector3.ProjectOnPlane(owner.transform.forward, Vector3.up);
                bool isRight = Vector3.Dot(Vector3.Cross(Vector3.up, level), towards) > 0f;
                ScreenMark.PlaceAtSide(wayMark, isRight, MarkSize, EdgeMargin);
                distance = isRight ? distance + " >" : "< " + distance;
            }

            wayDistance.text = distance;
        }

        /// <summary>What to do now, or nothing when it is clear.</summary>
        private string Hint(bool isFlying)
        {
            bool isEasy = GameSettings.EasyControls;
            string pull = isEasy != GameSettings.InvertPitch ? "W / STICK UP" : "S / STICK DOWN";
            if (!isFlying)
            {
                if (flight.Judge.IsRollingOut)
                {
                    return isEasy ? "" : "HOLD Z / L2 TO BRAKE";
                }

                return owner.ForwardSpeed > RotateSpeed ? $"LIFT THE NOSE: {pull}"
                    : owner.Input.Throttle < 0.95f ? "FULL POWER TO TAKE OFF: HOLD SHIFT / R2" : "";
            }

            if (pilot != null && pilot.Aim != null && pilot.Aim.IsLanding)
            {
                return "LANDING BY ITSELF";
            }

            float height = flight.Gear.WheelsPosition.y;
            if (!flight.IsComingIn)
            {
                bool canFold = !isEasy && flight.Gear.IsDown && height > GearUpHeight;
                return canFold ? "GEAR UP: X / CROSS" : "";
            }

            return isEasy ? "LET GO OF EVERYTHING TO LAND"
                : !flight.Gear.IsDown ? "GEAR DOWN: X / CROSS"
                : owner.ForwardSpeed > TooFast ? "SLOW DOWN: HOLD Z / L2"
                : "FLY DOWN THROUGH THE GATES";
        }

        private void ShowReport(LandingReport landing)
        {
            reportUntil = Time.time + reportTime;
            hint.text = "";
            report.text = Describe(landing, flight.Judge.Best);
        }

        /// <summary>The mark in big letters and, under it, where it comes from.</summary>
        public static string Describe(LandingReport landing, int best)
        {
            if (!landing.IsOnWheels)
            {
                return "BELLY LANDING\n<size=45%>THE LANDING GEAR WAS UP</size>";
            }

            string grade = landing.Score >= 90 ? "PERFECT LANDING" : landing.Score >= 75 ? "GREAT LANDING" : landing.Score >= 50 ? "GOOD LANDING" : "ROUGH LANDING";
            string place = !landing.IsOnRunway ? "OFF THE RUNWAY"
                : $"{landing.Offset:0} m OFF THE MIDDLE  /  {Mathf.Abs(landing.PastMarks):0} m {(landing.PastMarks < 0f ? "BEFORE" : "PAST")} THE MARKS";
            string record = landing.Score >= best ? "NEW BEST" : $"BEST {best}";
            string sink = landing.Sink.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            return $"{grade}  {landing.Score}\n<size=45%>{sink} m/s DOWN  /  {place}\n{record}</size>";
        }

        private void Forget()
        {
            if (flight != null && flight.Judge != null)
            {
                flight.Judge.Landed -= ShowReport;
            }

            flight = null;
            pilot = null;
            if (hint != null && report != null)
            {
                hint.text = "";
                report.text = "";
            }
        }
    }
}
