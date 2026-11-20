using FlightSimulator.Combat;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Plays an explosion where the plane crashes (see <see cref="ExplosionEffect"/>: fire that
    /// turns into smoke, a smoke column and a short flash). It only listens to
    /// <see cref="PlaneCrash.Crashed"/>, like the HUD and the restart.
    /// </summary>
    [RequireComponent(typeof(PlaneCrash))]
    public class CrashExplosion : MonoBehaviour
    {
        [Tooltip("Material for the fire and smoke particles (URP Particles Unlit works).")]
        [SerializeField] private Material particleMaterial;

        [Tooltip("Overall size of the explosion. 1 suits the test plane.")]
        [SerializeField, Min(0.1f)] private float scale = 1f;

        [Header("Flash")]
        [SerializeField] private Color flashColor = new Color(1f, 0.6f, 0.25f);
        [SerializeField, Min(0f)] private float flashIntensity = 8f;
        [SerializeField, Min(0.01f)] private float flashDuration = 0.6f;

        private PlaneCrash crash;

        private void Awake()
        {
            crash = GetComponent<PlaneCrash>();
        }

        private void OnEnable()
        {
            crash.Crashed += OnCrashed;
        }

        private void OnDisable()
        {
            crash.Crashed -= OnCrashed;
        }

        private void OnCrashed(PlaneCrash crashedPlane)
        {
            if (particleMaterial == null)
            {
                Debug.LogWarning($"{name}: CrashExplosion has no particle material, so only the flash plays.", this);
            }

            ExplosionEffect.Spawn(transform.position, particleMaterial, scale, flashColor, flashIntensity, flashDuration);
        }
    }
}
