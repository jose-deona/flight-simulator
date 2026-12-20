using FlightSimulator.Cameras;
using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// The 3D cockpit of a plane: builds the model around the pilot's eye with
    /// <see cref="CockpitModel"/> and an <see cref="InstrumentPanel"/> on its dashboard screen with
    /// the artificial horizon, compass, airspeed, altitude and minimap, all fed by the plane's
    /// <see cref="PlaneController"/>.
    ///
    /// It is only shown, and the instruments only updated, while the player is in the cockpit
    /// view of <see cref="CameraViewSwitcher"/>; from behind, the plane looks as before.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class PlaneCockpit : MonoBehaviour
    {
        [Tooltip("Material of the dashboard, consoles, stick and canopy frame.")]
        [SerializeField] private Material frameMaterial;

        [Tooltip("Unlit material for the instrument screen; the instruments are drawn into its texture.")]
        [SerializeField] private Material screenMaterial;

        [Tooltip("Transparent material for the glass of the head-up display, such as the canopy's.")]
        [SerializeField] private Material glassMaterial;

        [Tooltip("Runtime UI theme (UnityDefaultRuntimeTheme), which gives the instrument labels their font.")]
        [SerializeField] private ThemeStyleSheet instrumentTheme;

        [Tooltip("Size of the instrument panel, in UI pixels. Keep it 4:1, like the screen.")]
        [SerializeField] private Vector2Int panelResolution = new Vector2Int(1280, 320);

        [Tooltip("Texture pixels for each UI pixel of the panel: 2 draws the instruments twice as sharp.")]
        [SerializeField, Range(1, 4)] private int panelSharpness = 2;

        [Tooltip("Width and height of each instrument on the texture, in pixels.")]
        [SerializeField, Min(64f)] private float instrumentSize = 240f;

        private PlaneController plane;
        private GameObject model;
        private InstrumentPanel panel;
        private Material screenInstance;
        private CameraViewSwitcher views;
        private bool shown;

        /// <summary>True while the cockpit is shown (the cockpit view is in use).</summary>
        public bool IsShown => shown;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();

            if (frameMaterial == null || screenMaterial == null || glassMaterial == null || instrumentTheme == null)
            {
                Debug.LogError($"{name}: PlaneCockpit needs the frame, screen and glass materials and the instrument theme assigned.", this);
                enabled = false;
                return;
            }

            panel = InstrumentPanel.Create(transform, instrumentTheme, panelResolution, panelSharpness, new CockpitInstrument[]
            {
                new AttitudeIndicator(instrumentSize),
                new HeadingIndicator(instrumentSize),
                new AirspeedIndicator(instrumentSize),
                new Altimeter(instrumentSize),
                new MinimapScreen(instrumentSize),
            });

            // Own copy of the material, so its texture is this cockpit's panel.
            screenInstance = new Material(screenMaterial) { name = "Cockpit Screen", mainTexture = panel.Texture };
            model = CockpitModel.Build(transform, frameMaterial, screenInstance, glassMaterial);
            Show(false);
        }

        private void Start()
        {
            // The view switcher lives with the cameras, not on the plane, so it is looked up once here.
            views = FindAnyObjectByType<CameraViewSwitcher>();
            if (views == null)
            {
                return;
            }

            views.ViewChanged += Show;
            Show(views.InCockpit);
        }

        // Late, after the flight model has moved the plane this frame.
        private void LateUpdate()
        {
            if (shown)
            {
                panel.Refresh(plane);
            }
        }

        private void Show(bool inCockpit)
        {
            shown = inCockpit;
            if (model != null)
            {
                model.SetActive(inCockpit);
            }
        }

        private void OnDestroy()
        {
            if (views != null)
            {
                views.ViewChanged -= Show;
            }

            if (screenInstance != null)
            {
                Destroy(screenInstance);
            }
        }
    }
}
