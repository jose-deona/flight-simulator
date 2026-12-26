using System;
using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// One round of a gun, drawn as a short tracer line. Bullets are not created and destroyed:
    /// the gun keeps them in a pool and calls <see cref="Launch"/> to reuse one, and the bullet
    /// hands itself back through the release callback when it hits something or runs out of range.
    ///
    /// Each frame it casts a ray along the stretch it is about to fly, so even at 900 m/s it
    /// cannot pass through a wall between two frames.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class Bullet : MonoBehaviour
    {
        private LineRenderer tracer;
        private WeaponStats stats;
        private Transform shooter;
        private Action<Bullet> release;
        private Vector3 velocity;
        private float timeLeft;
        private float distanceFlown;
        private bool flying;
        private bool harmless;

        /// <summary>Sets up the tracer once, when the pool creates the bullet.</summary>
        public void Init(WeaponStats weaponStats)
        {
            stats = weaponStats;
            tracer = GetComponent<LineRenderer>();
            tracer.useWorldSpace = true;
            tracer.positionCount = 2;
            tracer.startWidth = tracer.endWidth = stats.TracerWidth;
            tracer.startColor = new Color(stats.TracerColour.r, stats.TracerColour.g, stats.TracerColour.b, 0f);
            tracer.endColor = stats.TracerColour;
            tracer.sharedMaterial = stats.TracerMaterial;
            tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tracer.receiveShadows = false;
        }

        /// <summary>Fires the bullet from <paramref name="position"/>.</summary>
        /// <param name="shooterRoot">Plane that fired it: the bullet never hits or damages it.</param>
        /// <param name="onFinished">Called once when the bullet is done, to give it back to the pool.</param>
        /// <param name="isHarmless">True to only draw it: it stops where it hits, but does no damage.</param>
        public void Launch(Vector3 position, Vector3 startVelocity, Transform shooterRoot, Action<Bullet> onFinished, bool isHarmless = false)
        {
            transform.position = position;
            velocity = startVelocity;
            shooter = shooterRoot;
            release = onFinished;
            harmless = isHarmless;
            timeLeft = stats.Lifetime;
            distanceFlown = 0f;
            flying = true;
            DrawTracer();
        }

        private void Update()
        {
            if (!flying)
            {
                return;
            }

            Vector3 step = velocity * Time.deltaTime;
            if (Physics.Raycast(transform.position, velocity, out RaycastHit hit, step.magnitude,
                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(shooter))
            {
                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (!harmless && target != null && !Team.AreAllies(shooter, target as Component))
                {
                    target.TakeDamage(stats.Damage, hit.point, shooter.gameObject);
                }

                Finish();
                return;
            }

            transform.position += step;
            distanceFlown += step.magnitude;
            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f)
            {
                Finish();
                return;
            }

            DrawTracer();
        }

        /// <summary>
        /// The line goes from a little behind the bullet (transparent) to the bullet (bright).
        /// It is never longer than the distance flown, so a fresh round does not draw a line
        /// back through the plane and the camera behind it.
        /// </summary>
        private void DrawTracer()
        {
            Vector3 head = transform.position;
            float length = Mathf.Min(stats.TracerLength, distanceFlown);
            tracer.SetPosition(0, head - velocity.normalized * length);
            tracer.SetPosition(1, head);
        }

        private void Finish()
        {
            // Guard against giving the same bullet back twice in one frame.
            if (!flying)
            {
                return;
            }

            flying = false;
            release?.Invoke(this);
        }
    }
}
