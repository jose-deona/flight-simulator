using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// A burning flare: a bright light with a smoke trail that is thrown out of a plane, slows
    /// down in the air, falls and burns out. While it burns it is an <see cref="IDecoy"/> that can
    /// draw homing missiles away from the plane.
    /// It moves itself (no Rigidbody or collider), so it never hits anything or the plane.
    /// </summary>
    public class Flare : MonoBehaviour, IDecoy
    {
        private FlareSettings settings;
        private Vector3 velocity;
        private float age;
        private Light glow;
        private TrailRenderer trail;

        public Transform Lure => transform;

        public bool IsActive => age < settings.BurnTime;

        /// <summary>Creates a burning flare at <paramref name="position"/> moving at <paramref name="startVelocity"/>.</summary>
        public static Flare Drop(FlareSettings settings, Vector3 position, Vector3 startVelocity)
        {
            var go = new GameObject("Flare");
            go.transform.position = position;

            var flare = go.AddComponent<Flare>();
            flare.settings = settings;
            flare.velocity = startVelocity;
            flare.BuildLook();
            Decoys.Add(flare);
            return flare;
        }

        private void BuildLook()
        {
            glow = gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = settings.Colour;
            glow.intensity = settings.LightIntensity;
            glow.range = 40f;

            trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 1f;
            trail.startWidth = 1.2f;
            trail.endWidth = 0.2f;
            trail.minVertexDistance = 1f;
            trail.sharedMaterial = settings.TrailMaterial;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(settings.Colour, 0.15f), new GradientColorKey(new Color(0.7f, 0.7f, 0.7f), 0.5f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = fade;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            age += deltaTime;

            // The air slows it down and gravity pulls it, so it drops behind and below the plane.
            velocity += Physics.gravity * deltaTime;
            velocity *= Mathf.Clamp01(1f - settings.Drag * deltaTime);
            transform.position += velocity * deltaTime;

            // Burns bright, then dims over the last third of its life.
            float burnLeft = 1f - age / settings.BurnTime;
            glow.intensity = settings.LightIntensity * Mathf.Clamp01(burnLeft * 3f);

            if (!IsActive)
            {
                BurnOut();
            }
        }

        /// <summary>Stops drawing missiles and lets the trail fade before removing the flare.</summary>
        private void BurnOut()
        {
            Decoys.Remove(this);
            trail.emitting = false;
            glow.enabled = false;
            enabled = false;
            Destroy(gameObject, trail.time);
        }

        private void OnDestroy()
        {
            Decoys.Remove(this);
        }
    }
}
