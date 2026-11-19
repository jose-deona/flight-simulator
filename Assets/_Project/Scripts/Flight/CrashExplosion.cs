using System.Collections;
using UnityEngine;

namespace FlightSimulator.Flight
{
    /// <summary>
    /// Plays a simple explosion where the plane crashes: a burst of fire that turns into
    /// smoke, a slower smoke column and a short flash of light. Everything is built from code
    /// with one particle material, so no effect assets are needed. It only listens to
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

            var explosion = new GameObject("Crash Explosion");
            explosion.transform.position = transform.position;

            if (particleMaterial != null)
            {
                CreateFire(explosion.transform);
                CreateSmoke(explosion.transform);
            }

            StartCoroutine(Flash(explosion.transform));
            Destroy(explosion, 8f);
        }

        /// <summary>Fast burst of large orange particles that darken and fade into smoke.</summary>
        private void CreateFire(Transform parent)
        {
            ParticleSystem fire = CreateSystem(parent, "Fire");
            var main = fire.main;
            main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(8f * scale, 30f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(3f * scale, 8f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.4f, 0.1f));
            main.gravityModifier = -0.2f;

            var emission = fire.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });

            var shape = fire.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 2f * scale;

            var colour = fire.colorOverLifetime;
            colour.enabled = true;
            colour.color = new ParticleSystem.MinMaxGradient(FadeTo(new Color(0.15f, 0.12f, 0.1f)));

            var size = fire.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));

            fire.Play();
        }

        /// <summary>Slower, longer-lived dark particles that rise from the crash site.</summary>
        private void CreateSmoke(Transform parent)
        {
            ParticleSystem smoke = CreateSystem(parent, "Smoke");
            var main = smoke.main;
            main.duration = 1.5f;
            main.startDelay = 0.15f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f * scale, 8f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(6f * scale, 14f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.2f, 0.2f, 0.2f, 0.8f), new Color(0.35f, 0.33f, 0.3f, 0.6f));
            main.gravityModifier = -0.05f;

            var emission = smoke.emission;
            emission.rateOverTime = 25f;

            var shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 3f * scale;

            var colour = smoke.colorOverLifetime;
            colour.enabled = true;
            colour.color = new ParticleSystem.MinMaxGradient(FadeTo(new Color(0.3f, 0.3f, 0.3f)));

            smoke.Play();
        }

        /// <summary>A particle system built from code: stopped, cleared, world space, destroyed when done.</summary>
        private ParticleSystem CreateSystem(Transform parent, string systemName)
        {
            var go = new GameObject(systemName);
            go.transform.SetParent(parent, false);

            var system = go.AddComponent<ParticleSystem>();

            // A new ParticleSystem starts playing at once; some settings (duration) can only change while stopped.
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = system.emission;
            emission.rateOverTime = 0f;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial;
            return system;
        }

        /// <summary>Gradient from the particle's own colour to <paramref name="end"/>, fading out.</summary>
        private static Gradient FadeTo(Color end)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(end, 0.5f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        /// <summary>Short point light that lights up the buildings around the crash and fades out.</summary>
        private IEnumerator Flash(Transform parent)
        {
            var go = new GameObject("Flash");
            go.transform.SetParent(parent, false);
            var flash = go.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = flashColor;
            flash.range = 60f * scale;

            for (float t = 0f; t < flashDuration; t += Time.deltaTime)
            {
                flash.intensity = flashIntensity * (1f - t / flashDuration);
                yield return null;
            }

            Destroy(go);
        }
    }
}
