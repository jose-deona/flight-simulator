using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Combat part of the HUD: a crosshair where the guns point, a marker on the plane being
    /// locked (it closes in while locking and turns red once locked), the plane's health bar
    /// the missiles left with the reload of the next one, and the LOCK / MISSILE warnings.
    /// It sits next to <see cref="FlightHud"/> on the same UIDocument and shows the same plane,
    /// so the plane is set in one place. Flight data stays in FlightHud; this class only does combat.
    /// </summary>
    [RequireComponent(typeof(UIDocument), typeof(FlightHud))]
    public class CombatHud : MonoBehaviour
    {
        private const string MarkerVisibleClass = "target-marker--visible";
        private const string MarkerLockedClass = "target-marker--locked";
        private const string CrosshairVisibleClass = "crosshair--visible";
        private const string HealthLowClass = "health-fill--low";
        private const string MissilesEmptyClass = "missile-count--empty";
        private const string LockWarningVisibleClass = "lock-warning--visible";
        private const string LockWarningLockedClass = "lock-warning--locked";
        private const string MissileWarningVisibleClass = "missile-warning--visible";

        /// <summary>Crosshair width and height in pixels; must match .crosshair in FlightHud.uss.</summary>
        private const float CrosshairSize = 36f;

        [Tooltip("Distance ahead of the nose (m) where the crosshair is drawn: where the rounds are aimed.")]
        [SerializeField, Min(1f)] private float aimDistance = 500f;

        [Tooltip("Size of the target marker in pixels when the lock starts and once it is locked.")]
        [SerializeField] private Vector2 markerSize = new Vector2(140f, 56f);

        [Tooltip("Times per second the MISSILE warning flashes.")]
        [SerializeField, Min(0.1f)] private float missileWarningFlashRate = 4f;

        [Tooltip("Health fraction below which the health bar turns red.")]
        [SerializeField, Range(0f, 1f)] private float lowHealth = 0.3f;

        private FlightHud flightHud;
        private VisualElement crosshair;
        private VisualElement targetMarker;
        private VisualElement healthFill;
        private VisualElement missileReload;
        private Label missileCount;
        private Label lockWarning;
        private VisualElement missileWarning;

        // Components of the shown plane, looked up again only when the plane changes.
        private PlaneController owner;
        private TargetLock targetLock;
        private Health health;
        private MissileLauncher missiles;
        private ThreatWarning threats;

        private void Awake()
        {
            flightHud = GetComponent<FlightHud>();
        }

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            crosshair = root?.Q<VisualElement>("crosshair");
            targetMarker = root?.Q<VisualElement>("target-marker");
            healthFill = root?.Q<VisualElement>("health-fill");
            missileReload = root?.Q<VisualElement>("missile-reload");
            missileCount = root?.Q<Label>("missile-count");
            lockWarning = root?.Q<Label>("lock-warning");
            missileWarning = root?.Q<VisualElement>("missile-warning");

            // Fail fast, like FlightHud: a renamed element would otherwise throw every frame.
            if (crosshair == null || targetMarker == null || healthFill == null || missileReload == null || missileCount == null
                || lockWarning == null || missileWarning == null)
            {
                Debug.LogError($"{name}: CombatHud needs the crosshair, target-marker, health-fill, missile-reload, missile-count, lock-warning and missile-warning elements in the UXML.", this);
                enabled = false;
            }
        }

        private void LateUpdate()
        {
            PlaneController plane = flightHud.Plane;
            Camera view = Camera.main;
            if (plane == null || view == null)
            {
                return;
            }

            if (owner != plane)
            {
                owner = plane;
                targetLock = plane.GetComponent<TargetLock>();
                health = plane.GetComponent<Health>();
                missiles = plane.GetComponent<MissileLauncher>();
                threats = plane.GetComponent<ThreatWarning>();
            }

            // Crashed planes neither aim nor lock.
            bool flying = plane.enabled;
            UpdateCrosshair(plane, view, flying);
            UpdateTargetMarker(view, flying);
            UpdateHealthBar();
            UpdateMissiles();
            UpdateThreats(flying);
        }

        private void UpdateCrosshair(PlaneController plane, Camera view, bool flying)
        {
            Vector3 aimPoint = plane.transform.position + plane.transform.forward * aimDistance;
            bool visible = flying && PlaceOnScreen(crosshair, aimPoint, view, CrosshairSize);
            crosshair.EnableInClassList(CrosshairVisibleClass, visible);
        }

        private void UpdateTargetMarker(Camera view, bool flying)
        {
            Health candidate = targetLock != null && flying ? targetLock.Candidate : null;
            if (candidate == null)
            {
                targetMarker.EnableInClassList(MarkerVisibleClass, false);
                return;
            }

            // The marker closes in on the target while locking.
            float size = Mathf.Lerp(markerSize.x, markerSize.y, targetLock.LockProgress);
            targetMarker.style.width = size;
            targetMarker.style.height = size;

            bool visible = PlaceOnScreen(targetMarker, candidate.transform.position, view, size);
            targetMarker.EnableInClassList(MarkerVisibleClass, visible);
            targetMarker.EnableInClassList(MarkerLockedClass, targetLock.IsLocked);
        }

        private void UpdateHealthBar()
        {
            float fraction = health != null ? health.Fraction : 0f;
            healthFill.style.width = Length.Percent(fraction * 100f);
            healthFill.EnableInClassList(HealthLowClass, fraction < lowHealth);
        }

        /// <summary>Missiles ready out of the full stock, and how far the next one is from reloading.</summary>
        private void UpdateMissiles()
        {
            if (missiles == null || !missiles.isActiveAndEnabled)
            {
                missileCount.text = "-";
                missileReload.style.width = Length.Percent(0f);
                missileCount.EnableInClassList(MissilesEmptyClass, false);
                return;
            }

            missileCount.text = $"{missiles.Ammo}/{missiles.MaxAmmo}";
            missileReload.style.width = Length.Percent(missiles.ReloadProgress * 100f);
            missileCount.EnableInClassList(MissilesEmptyClass, missiles.Ammo == 0);
        }

        /// <summary>
        /// LOCK while someone is locking on (yellow) or has locked on (red), and a flashing MISSILE
        /// while a missile is chasing the plane. Both read the plane's ThreatWarning.
        /// </summary>
        private void UpdateThreats(bool flying)
        {
            bool beingLocked = flying && threats != null && threats.IsBeingLocked;
            lockWarning.EnableInClassList(LockWarningVisibleClass, beingLocked);
            lockWarning.EnableInClassList(LockWarningLockedClass, beingLocked && threats.IsLocked);

            bool missileIncoming = flying && threats != null && threats.IncomingMissiles > 0;
            bool flashOn = Mathf.Repeat(Time.time * missileWarningFlashRate, 1f) < 0.5f;
            missileWarning.EnableInClassList(MissileWarningVisibleClass, missileIncoming && flashOn);
        }

        /// <summary>
        /// Centres <paramref name="element"/>, a square of <paramref name="size"/> pixels, on the
        /// screen position of a world point. Returns false when the point is behind the camera,
        /// where it cannot be drawn.
        /// </summary>
        private static bool PlaceOnScreen(VisualElement element, Vector3 worldPoint, Camera view, float size)
        {
            if (view.WorldToViewportPoint(worldPoint).z <= 0f || element.panel == null)
            {
                return false;
            }

            Vector2 panelPoint = RuntimePanelUtils.CameraTransformWorldToPanel(element.panel, worldPoint, view);
            element.style.left = panelPoint.x - size / 2f;
            element.style.top = panelPoint.y - size / 2f;
            return true;
        }
    }
}
