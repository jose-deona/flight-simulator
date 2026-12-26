using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Moves a plane's ailerons, elevator, rudder and air brake with its pilot's commands, so the player sees
    /// the stick on the wings and the tail, and can tell what an enemy is about to do.
    ///
    /// It reads the same <see cref="PlaneInput"/> the <see cref="PlaneController"/> flies with, so
    /// it works for the player, the agent and the drones alike. It is only a visual: the surfaces
    /// have no colliders and do not change the flight model, the mass or the inertia.
    ///
    /// The surfaces are not broken off by <see cref="PlaneCrash"/>, which only takes the parts with
    /// colliders, so they are hidden when the plane crashes and shown again on respawn.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class ControlSurfaces : MonoBehaviour, IRespawnable
    {
        [Tooltip("Parent of the moving surfaces and the stabilizer, hidden when the plane crashes.")]
        [SerializeField] private GameObject parts;

        [Tooltip("How fast the surfaces move, in degrees per second, like a real plane's actuators.")]
        [SerializeField, Min(1f)] private float deflectionSpeed = 90f;

        [SerializeField] private ControlSurface[] surfaces = new ControlSurface[0];

        private PlaneController plane;
        private PlaneCrash crash;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            crash = GetComponent<PlaneCrash>();

            foreach (ControlSurface surface in surfaces)
            {
                surface.Initialize();
            }
        }

        private void OnEnable()
        {
            if (crash != null)
            {
                crash.Crashed += OnCrashed;
            }
        }

        private void OnDisable()
        {
            if (crash != null)
            {
                crash.Crashed -= OnCrashed;
            }
        }

        // After Update, so the surfaces show the commands the pilots gave this frame. With the match
        // paused, deltaTime is 0 and the surfaces stay where they are.
        private void LateUpdate()
        {
            float maxStep = deflectionSpeed * Time.deltaTime;
            foreach (ControlSurface surface in surfaces)
            {
                surface.Follow(plane.Input, maxStep);
            }
        }

        public void OnRespawn()
        {
            foreach (ControlSurface surface in surfaces)
            {
                surface.Center();
            }

            SetPartsVisible(true);
        }

        private void OnCrashed(PlaneCrash crashed)
        {
            SetPartsVisible(false);
        }

        private void SetPartsVisible(bool visible)
        {
            if (parts != null)
            {
                parts.SetActive(visible);
            }
        }
    }
}
