using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Combat part of the HUD: a crosshair where the guns point, a marker on the plane being
    /// locked (it closes in while locking and turns red once locked), the plane's health bar
    /// the missiles and flares left with the reload of the next one, the LOCK / MISSILE warnings
    /// and the gun heat with its OVERHEAT message.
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
        private const string StockEmptyClass = "stock-count--empty";
        private const string LockWarningVisibleClass = "lock-warning--visible";
        private const string LockWarningLockedClass = "lock-warning--locked";
        private const string MissileWarningVisibleClass = "missile-warning--visible";
        private const string GunHotClass = "gun-heat-fill--hot";
        private const string OverheatVisibleClass = "overheat-warning--visible";

        /// <summary>Crosshair width and height in pixels; must match .crosshair in FlightHud.uss.</summary>
        private const float CrosshairSize = 36f;

        [Tooltip("Distance ahead of the nose (m) where the crosshair is drawn: where the rounds are aimed.")]
        [SerializeField, Min(1f)] private float aimDistance = 500f;

        [Tooltip("Size of the target marker in pixels when the lock starts and once it is locked.")]
        [SerializeField] private Vector2 markerSize = new Vector2(140f, 56f);

        [Tooltip("Times per second the MISSILE warning flashes.")]
        [SerializeField, Min(0.1f)] private float missileWarningFlashRate = 4f;

        [Tooltip("Gun heat above which the heat bar turns red, as a warning before it overheats.")]
        [SerializeField, Range(0f, 1f)] private float hotGun = 0.75f;

        [Tooltip("Health fraction below which the health bar turns red.")]
        [SerializeField, Range(0f, 1f)] private float lowHealth = 0.3f;

        private FlightHud flightHud;
        private VisualElement crosshair;
        private VisualElement targetMarker;
        private VisualElement healthFill;
        private VisualElement missileReload;
        private Label missileCount;
        private VisualElement flareReload;
        private Label flareCount;
        private Label lockWarning;
        private VisualElement missileWarning;
        private VisualElement gunHeatFill;
        private VisualElement overheatWarning;

        // Components of the shown plane, looked up again only when the plane changes.
        private PlaneController owner;
        private TargetLock targetLock;
        private Health health;
        private MissileLauncher missiles;
        private FlareDispenser flares;
        private ThreatWarning threats;
        private MachineGun gun;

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
            flareReload = root?.Q<VisualElement>("flare-reload");
            flareCount = root?.Q<Label>("flare-count");
            lockWarning = root?.Q<Label>("lock-warning");
            missileWarning = root?.Q<VisualElement>("missile-warning");
            gunHeatFill = root?.Q<VisualElement>("gun-heat-fill");
            overheatWarning = root?.Q<VisualElement>("overheat-warning");

            // Fail fast, like FlightHud: a renamed element would otherwise throw every frame.
            if (crosshair == null || targetMarker == null || healthFill == null || missileReload == null || missileCount == null
                || flareReload == null || flareCount == null || lockWarning == null || missileWarning == null
                || gunHeatFill == null || overheatWarning == null)
            {
                Debug.LogError($"{name}: CombatHud needs the crosshair, target-marker, health-fill, missile-reload, missile-count, flare-reload, flare-count, lock-warning, missile-warning, gun-heat-fill and overheat-warning elements in the UXML.", this);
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
                flares = plane.GetComponent<FlareDispenser>();
                threats = plane.GetComponent<ThreatWarning>();
                gun = plane.GetComponent<MachineGun>();
            }

            // Crashed planes neither aim nor lock.
            bool flying = plane.enabled;
            UpdateCrosshair(plane, view, flying);
            UpdateTargetMarker(view, flying);
            UpdateHealthBar();
            UpdateStocks();
            UpdateThreats(flying);
            UpdateGunHeat(flying);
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

        /// <summary>Missiles and flares left out of the full stock, and how far the next one is from reloading.</summary>
        private void UpdateStocks()
        {
            bool hasMissiles = missiles != null && missiles.isActiveAndEnabled;
            ShowStock(missileCount, missileReload, hasMissiles,
                hasMissiles ? missiles.Ammo : 0, hasMissiles ? missiles.MaxAmmo : 0, hasMissiles ? missiles.ReloadProgress : 0f);

            bool hasFlares = flares != null && flares.isActiveAndEnabled;
            ShowStock(flareCount, flareReload, hasFlares,
                hasFlares ? flares.Count : 0, hasFlares ? flares.MaxCount : 0, hasFlares ? flares.ReloadProgress : 0f);
        }

        /// <summary>
        /// One stock row: "ready/full" (red when empty) and a bar that fills while the next one
        /// reloads. "-" and an empty bar for a plane that does not carry it.
        /// </summary>
        private static void ShowStock(Label count, VisualElement reload, bool carried, int ready, int full, float reloadProgress)
        {
            count.text = carried ? $"{ready}/{full}" : "-";
            reload.style.width = Length.Percent(carried ? reloadProgress * 100f : 0f);
            count.EnableInClassList(StockEmptyClass, carried && ready == 0);
        }

        /// <summary>Gun heat bar (red when hot) and the OVERHEAT message while the gun is blocked.</summary>
        private void UpdateGunHeat(bool flying)
        {
            float heat = gun != null && gun.isActiveAndEnabled ? gun.Heat : 0f;
            gunHeatFill.style.width = Length.Percent(heat * 100f);
            gunHeatFill.EnableInClassList(GunHotClass, heat >= hotGun);
            overheatWarning.EnableInClassList(OverheatVisibleClass, flying && gun != null && gun.IsOverheated);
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
