using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Effects
{
    /// <summary>
    /// A damaged plane trails smoke: thin and grey once it is hurt, thick and black with fire when
    /// it is about to go down. So the player can tell from afar which enemy is nearly finished,
    /// and see their own damage in the chase view. It stops when the plane crashes or respawns.
    ///
    /// The smoke is emitted by distance, not by time, so the trail stays even at any speed.
    /// </summary>
    [RequireComponent(typeof(PlaneController), typeof(Health))]
    public class DamageSmoke : MonoBehaviour, IRespawnable
    {
        [Tooltip("Soft alpha-blended particle material (URP ParticlesUnlit).")]
        [SerializeField] private Material smokeMaterial;

        [Tooltip("Where the smoke comes out, in the plane's axes: behind the cockpit, on the spine.")]
        [SerializeField] private Vector3 source = new Vector3(0f, 0.4f, -1.5f);

        [Tooltip("Health fraction below which the plane starts to smoke.")]
        [SerializeField, Range(0f, 1f)] private float smokeBelow = 0.6f;

        [Tooltip("Health fraction below which the smoke turns black and the plane burns.")]
        [SerializeField, Range(0f, 1f)] private float fireBelow = 0.3f;

        [Tooltip("Smoke puffs per metre flown at the worst damage.")]
        [SerializeField, Min(0f)] private float puffsPerMetre = 0.6f;

        private PlaneController plane;
        private Health health;
        private ParticleSystem smoke;
        private ParticleSystem fire;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            health = GetComponent<Health>();
            smoke = CreateSmoke();
            fire = CreateFire();
        }

        private void LateUpdate()
        {
            float damage = plane.enabled && !health.IsDead ? DamageLevel(health.Fraction, smokeBelow) : 0f;
            float burning = plane.enabled && !health.IsDead ? DamageLevel(health.Fraction, fireBelow) : 0f;

            var smokeEmission = smoke.emission;
            // A first hit already shows as a light plume, which thickens with the damage.
            smokeEmission.rateOverDistance = damage > 0f ? puffsPerMetre * (0.35f + 0.65f * damage) : 0f;

            // Grey while it is only smoking, black as the fire takes hold.
            var smokeMain = smoke.main;
            Color grey = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            Color black = new Color(0.08f, 0.08f, 0.08f, 0.85f);
            smokeMain.startColor = Color.Lerp(grey, black, burning);

            var fireEmission = fire.emission;
            fireEmission.rateOverDistance = burning > 0f ? 0.4f + 0.6f * burning : 0f;
        }

        /// <summary>
        /// The plane is repaired and jumps back to its start: nothing is emitted along the jump,
        /// and the old smoke is cleared.
        /// </summary>
        public void OnRespawn()
        {
            foreach (ParticleSystem system in new[] { smoke, fire })
            {
                var emission = system.emission;
                emission.rateOverDistance = 0f;
                system.Clear();
            }
        }

        /// <summary>
        /// 0 at or above <paramref name="threshold"/> of health, rising to 1 with no health left.
        /// Public and static so it can be checked without Unity.
        /// </summary>
        public static float DamageLevel(float healthFraction, float threshold)
        {
            if (threshold <= 0f || healthFraction >= threshold)
            {
                return 0f;
            }

            return Mathf.Clamp01(1f - healthFraction / threshold);
        }

        private ParticleSystem CreateSmoke()
        {
            ParticleSystem system = CreateSystem("Damage Smoke");
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.03f;
            main.maxParticles = 600;

            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 4f));

            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0f, 1f) });
            colour.color = new ParticleSystem.MinMaxGradient(fade);

            system.Play();
            return system;
        }

        private ParticleSystem CreateFire()
        {
            ParticleSystem system = CreateSystem("Damage Fire");
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.45f, 0.1f));
            main.maxParticles = 200;

            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.6f, 0.2f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colour.color = new ParticleSystem.MinMaxGradient(fade);

            system.Play();
            return system;
        }

        /// <summary>A looping world-space system at the source, emitting nothing until told.</summary>
        private ParticleSystem CreateSystem(string systemName)
        {
            var go = new GameObject(systemName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = source;

            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = system.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.3f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smokeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }
    }
}
