using System.Collections.Generic;
using FlightSimulator.Cameras;
using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Round, heading-up minimap in a corner of the HUD: the picture from a
    /// <see cref="MinimapCamera"/>, a compass ring (N, E, S, W) that turns with the plane,
    /// the plane in the centre and a marker for every other plane. The plane being locked is
    /// yellow and the locked one red, like the lock marker of <see cref="CombatHud"/>, and allies are
    /// blue, like their tags of <see cref="AlliesHud"/>; planes out of range sit on the edge, in their direction.
    ///
    /// It shows the same plane as <see cref="FlightHud"/> on the same UIDocument and creates
    /// its own camera, so adding the component to the HUD is all the set-up it needs.
    /// </summary>
    [RequireComponent(typeof(UIDocument), typeof(FlightHud))]
    public class MinimapHud : MonoBehaviour
    {
        private const string HiddenClass = "minimap--hidden";
        private const string MarkerClass = "minimap-marker";
        private const string MarkerEdgeClass = "minimap-marker--edge";
        private const string MarkerLockingClass = "minimap-marker--locking";
        private const string MarkerAllyClass = "minimap-marker--ally";
        private const string MarkerLockedClass = "minimap-marker--locked";

        /// <summary>How far from the centre (as a fraction of the radius) the compass letters sit.</summary>
        private const float CompassRadius = 0.84f;

        /// <summary>How far from the centre (as a fraction of the radius) out-of-range markers sit.</summary>
        private const float EdgeRadius = 0.92f;

        private static readonly string[] CompassNames = { "compass-n", "compass-e", "compass-s", "compass-w" };

        [Tooltip("Distance (m) from the centre of the minimap to its edge.")]
        [SerializeField, Min(50f)] private float range = 1200f;

        [Tooltip("Width and height of the minimap picture, in pixels. Low is enough and cheaper.")]
        [SerializeField, Range(64, 1024)] private int resolution = 256;

        [Tooltip("How many times a second the minimap picture is redrawn.")]
        [SerializeField, Range(1f, 60f)] private float updatesPerSecond = 20f;

        [Tooltip("Layers drawn on the minimap.")]
        [SerializeField] private LayerMask cullingMask = ~(1 << 5);

        private FlightHud flightHud;
        private MinimapCamera minimapCamera;

        private VisualElement minimap;
        private VisualElement frame;
        private VisualElement picture;
        private VisualElement markerLayer;
        private readonly VisualElement[] compass = new VisualElement[4];
        private readonly List<VisualElement> markers = new List<VisualElement>();

        // Components of the shown plane, looked up again only when the plane changes.
        private PlaneController owner;
        private Health ownHealth;
        private TargetLock targetLock;

        private void Awake()
        {
            flightHud = GetComponent<FlightHud>();
            minimapCamera = MinimapCamera.Create(resolution, cullingMask, updatesPerSecond);
        }

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            minimap = root?.Q<VisualElement>("minimap");
            frame = root?.Q<VisualElement>("minimap-frame");
            picture = root?.Q<VisualElement>("minimap-picture");
            markerLayer = root?.Q<VisualElement>("minimap-markers");
            for (int i = 0; i < CompassNames.Length; i++)
            {
                compass[i] = root?.Q<VisualElement>(CompassNames[i]);
            }

            // Fail fast, like FlightHud: a renamed element would otherwise throw every frame.
            if (minimap == null || frame == null || picture == null || markerLayer == null || System.Array.IndexOf(compass, null) >= 0)
            {
                Debug.LogError($"{name}: MinimapHud needs the minimap, minimap-frame, minimap-picture, minimap-markers and compass-n/e/s/w elements in the UXML.", this);
                enabled = false;
                return;
            }

            // The UIDocument usually rebuilds its tree when enabled; start from no markers either way.
            markerLayer.Clear();
            markers.Clear();
            picture.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(minimapCamera.Texture));

            if (minimap.Q<MinimapPlaneIcon>() == null)
            {
                var planeIcon = new MinimapPlaneIcon();
                planeIcon.AddToClassList("minimap-plane");
                minimap.Add(planeIcon);
            }
        }

        private void OnDisable()
        {
            // Without a target the camera stops rendering.
            if (minimapCamera != null)
            {
                minimapCamera.Target = null;
            }
        }

        private void LateUpdate()
        {
            PlaneController plane = flightHud.Plane;
            if (owner != plane)
            {
                owner = plane;
                ownHealth = plane != null ? plane.GetComponent<Health>() : null;
                targetLock = plane != null ? plane.GetComponent<TargetLock>() : null;
            }

            minimapCamera.Target = plane;
            minimapCamera.Range = range;

            bool visible = plane != null && minimapCamera.HasRendered;
            minimap.EnableInClassList(HiddenClass, !visible);

            float radius = frame.resolvedStyle.width * 0.5f;
            if (!visible || float.IsNaN(radius) || radius <= 0f)
            {
                return;
            }

            // Everything is placed with the centre and heading of the picture on screen, not the
            // plane's current ones, so it lines up with the picture between redraws.
            float heading = minimapCamera.RenderedHeading;
            UpdateCompass(heading, radius);
            UpdateMarkers(minimapCamera.RenderedCentre, heading, radius);
        }

        /// <summary>Puts N, E, S and W around the ring, turned against the plane's heading.</summary>
        private void UpdateCompass(float heading, float radius)
        {
            for (int i = 0; i < compass.Length; i++)
            {
                // N is at bearing 0, E at 90, S at 180, W at 270.
                float angle = (i * 90f - heading) * Mathf.Deg2Rad;
                var offset = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * (radius * CompassRadius);
                Place(compass[i], radius, offset);
            }
        }

        /// <summary>One marker per other living plane, reusing the marker elements from earlier frames.</summary>
        private void UpdateMarkers(Vector3 centre, float heading, float radius)
        {
            Transform locking = targetLock != null && !targetLock.IsLocked && targetLock.Candidate != null ? targetLock.Candidate.transform : null;
            Transform locked = targetLock != null ? targetLock.CurrentTarget : null;

            int used = 0;
            foreach (Health other in Health.Active)
            {
                if (other == ownHealth || other.IsDead)
                {
                    continue;
                }

                Vector2 onMap = ToMap(other.transform.position - centre, heading) / range;
                bool outOfRange = onMap.sqrMagnitude > EdgeRadius * EdgeRadius;
                if (outOfRange)
                {
                    onMap = onMap.normalized * EdgeRadius;
                }

                VisualElement marker = GetMarker(used++);
                marker.EnableInClassList(MarkerEdgeClass, outOfRange);
                marker.EnableInClassList(MarkerAllyClass, Team.AreAllies(ownHealth, other));
                marker.EnableInClassList(MarkerLockingClass, other.transform == locking);
                marker.EnableInClassList(MarkerLockedClass, other.transform == locked);

                // Up on screen is forward on the map.
                Place(marker, radius, new Vector2(onMap.x, -onMap.y) * radius);
            }

            for (int i = used; i < markers.Count; i++)
            {
                markers[i].style.display = DisplayStyle.None;
            }
        }

        /// <summary>
        /// A world offset from the centre, seen with the heading at the top: x to the right of the
        /// heading, y ahead of it, in metres.
        /// </summary>
        private static Vector2 ToMap(Vector3 offset, float heading)
        {
            float radians = heading * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(offset.x * cos - offset.z * sin, offset.x * sin + offset.z * cos);
        }

        private VisualElement GetMarker(int index)
        {
            if (index == markers.Count)
            {
                var marker = new VisualElement { pickingMode = PickingMode.Ignore };
                marker.AddToClassList(MarkerClass);
                markerLayer.Add(marker);
                markers.Add(marker);
            }

            VisualElement found = markers[index];
            found.style.display = DisplayStyle.Flex;
            return found;
        }

        /// <summary>Centres an element (centred on its position by the style sheet) at an offset from the middle of the map.</summary>
        private static void Place(VisualElement element, float radius, Vector2 offsetFromCentre)
        {
            element.style.left = radius + offsetFromCentre.x;
            element.style.top = radius + offsetFromCentre.y;
        }

        private void OnDestroy()
        {
            if (minimapCamera != null)
            {
                Destroy(minimapCamera.gameObject);
            }
        }
    }
}
