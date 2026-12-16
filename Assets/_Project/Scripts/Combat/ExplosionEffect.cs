using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// A simple explosion built from code: a burst of fire that turns into smoke, a slower
    /// smoke column and a short flash of light. It only needs one particle material, so no
    /// effect assets are needed. Shared by plane crashes and missile blasts.
    /// </summary>
    public static class ExplosionEffect
    {
        /// <summary>
        /// Raised for every explosion with its position and scale, so other modules (the sound) can
        /// react without this one knowing them. Listeners must unsubscribe when they are disabled.
        /// </summary>
        public static event System.Action<Vector3, float> Spawned;

        /// <summary>Spawns an explosion at <paramref name="position"/>; it removes itself when done.</summary>
        /// <param name="particleMaterial">Material for the fire and smoke (URP Particles Unlit works). Null plays only the flash.</param>
        /// <param name="scale">Overall size. 1 suits a crashing plane.</param>
        public static GameObject Spawn(Vector3 position, Material particleMaterial, float scale,
                                       Color flashColor, float flashIntensity, float flashDuration)
        {
            var explosion = new GameObject("Explosion");
            explosion.transform.position = position;

            if (particleMaterial != null)
            {
                CreateFire(explosion.transform, particleMaterial, scale);
                CreateSparks(explosion.transform, particleMaterial, scale);
                CreateSmoke(explosion.transform, particleMaterial, scale);
            }

            var flash = new GameObject("Flash").AddComponent<ExplosionFlash>();
            flash.transform.SetParent(explosion.transform, false);
            flash.Play(flashColor, flashIntensity, flashDuration, 60f * scale);

            Object.Destroy(explosion, 10f);
            Spawned?.Invoke(position, scale);
            return explosion;
        }

        /// <summary>Fast burst of large orange particles that darken and fade into smoke.</summary>
        private static void CreateFire(Transform parent, Material material, float scale)
        {
            ParticleSystem fire = CreateSystem(parent, "Fire", material);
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

        /// <summary>
        /// Burning fragments thrown out in every direction, drawn stretched along their motion so
        /// they read as streaks, that arc down under gravity and cool from white to red.
        /// </summary>
        private static void CreateSparks(Transform parent, Material material, float scale)
        {
            ParticleSystem sparks = CreateSystem(parent, "Sparks", material);
            var main = sparks.main;
            main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(25f * scale, 70f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f * scale, 0.9f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.8f), new Color(1f, 0.7f, 0.3f));
            main.gravityModifier = 1f;

            var emission = sparks.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 45) });

            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1f * scale;

            // Air slows them, so they fan out and then fall instead of flying off in straight lines.
            var drag = sparks.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0f;
            drag.drag = 0.8f;
            drag.dampen = 0f;

            var colour = sparks.colorOverLifetime;
            colour.enabled = true;
            var cool = new Gradient();
            cool.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.45f, 0.15f), 0.5f), new GradientColorKey(new Color(0.4f, 0.1f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = new ParticleSystem.MinMaxGradient(cool);

            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.06f;
            renderer.lengthScale = 2f;

            sparks.Play();
        }

        /// <summary>Slower, longer-lived dark particles that rise from the explosion.</summary>
        private static void CreateSmoke(Transform parent, Material material, float scale)
        {
            ParticleSystem smoke = CreateSystem(parent, "Smoke", material);
            var main = smoke.main;
            main.duration = 1.5f;
            main.startDelay = 0.15f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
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

            // The smoke keeps spreading as it rises.
            var size = smoke.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 2f));

            smoke.Play();
        }

        /// <summary>A particle system built from code: stopped, cleared, world space, destroyed when done.</summary>
        private static ParticleSystem CreateSystem(Transform parent, string systemName, Material material)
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

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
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
    }
}
