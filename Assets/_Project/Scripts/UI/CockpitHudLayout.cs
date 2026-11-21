using FlightSimulator.Cameras;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Changes the HUD layout in the cockpit view, so nothing is shown twice: the cockpit
    /// instruments already show the speed, altitude, heading and minimap, so the HUD hides them
    /// and keeps the rest (angle of attack, throttle, health, missiles, crosshair, lock marker and
    /// warnings). It only adds a class to the HUD root; the style sheet decides what hides.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class CockpitHudLayout : MonoBehaviour
    {
        /// <summary>Class on the HUD root while in the cockpit view, used by FlightHud.uss.</summary>
        private const string CockpitClass = "hud--cockpit";

        private CameraViewSwitcher views;
        private VisualElement hud;

        private void OnEnable()
        {
            // The UIDocument rebuilds its tree when enabled, so find the root again and reapply.
            hud = GetComponent<UIDocument>().rootVisualElement?.Q<VisualElement>("hud");
            if (hud == null)
            {
                Debug.LogError($"{name}: CockpitHudLayout needs an element named \"hud\" in the UXML.", this);
                enabled = false;
                return;
            }

            Apply(views != null && views.InCockpit);
        }

        private void Start()
        {
            // The view switcher lives with the cameras, not on the HUD, so it is looked up once here.
            views = FindAnyObjectByType<CameraViewSwitcher>();
            if (views == null)
            {
                return;
            }

            views.ViewChanged += Apply;
            Apply(views.InCockpit);
        }

        private void Apply(bool inCockpit)
        {
            hud?.EnableInClassList(CockpitClass, inCockpit);
        }

        private void OnDestroy()
        {
            if (views != null)
            {
                views.ViewChanged -= Apply;
            }
        }
    }
}
