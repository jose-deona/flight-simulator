using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Effects
{
    /// <summary>
    /// White vapour trails from the wing tips when the plane pulls hard, as the low pressure at
    /// the tips condenses the air. They start above a load factor (g) and grow denser with it, so a
    /// hard turn draws two white lines in the sky.
    /// </summary>
    [RequireComponent(typeof(PlaneController), typeof(Rigidbody))]
    public class WingVapor : MonoBehaviour, IRespawnable
    {
        [Tooltip("Soft alpha-blended particle material (URP ParticlesUnlit).")]
        [SerializeField] private Material vaporMaterial;

        [Tooltip("Right wing tip, in the plane's axes; the left one is its mirror.")]
        [SerializeField] private Vector3 rightTip = new Vector3(4.95f, 0f, -0.95f);

        [Tooltip("Load factor (g) at which the trails appear.")]
        [SerializeField, Min(1f)] private float startLoad = 5f;

        [Tooltip("Load factor (g) at which the trails are at their densest.")]
        [SerializeField, Min(1f)] private float fullLoad = 9f;

        [Tooltip("Speed (m/s) below which there are no trails, however hard the pull.")]
        [SerializeField, Min(0f)] private float minSpeed = 60f;

        [Tooltip("Seconds a trail stays in the air.")]
        [SerializeField, Min(0.05f)] private float trailTime = 0.7f;

        private PlaneController plane;
        private Rigidbody body;
        private TrailRenderer[] trails;
        private Vector3 lastVelocity;
        private float load = 1f;
        private bool resync = true;

        /// <summary>Load factor felt by the pilot, in g, smoothed.</summary>
        public float Load => load;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            body = GetComponent<Rigidbody>();
            trails = new[] { Trail("Left Wing Vapor", Vector3.Scale(rightTip, new Vector3(-1f, 1f, 1f))), Trail("Right Wing Vapor", rightTip) };
        }

        private void OnEnable()
        {
            resync = true;
            load = 1f;
        }

        /// <summary>
        /// The plane jumps back to its start: the trails are cleared, so they do not draw a line
        /// across the map, and the jump in speed is not taken for a hard pull.
        /// </summary>
        public void OnRespawn()
        {
            foreach (TrailRenderer trail in trails)
            {
                trail.emitting = false;
                trail.Clear();
            }

            resync = true;
            load = 1f;
        }

        private void FixedUpdate()
        {
            Vector3 velocity = body.linearVelocity;
            if (resync)
            {
                // First step after a start or a respawn: there is no previous velocity to compare.
                lastVelocity = velocity;
                resync = false;
                return;
            }

            // Clamped, so a velocity set by code (a respawn, a new training episode) is no more than a hard pull.
            float measured = Mathf.Clamp(LoadFactor(velocity - lastVelocity, Time.fixedDeltaTime, transform.up, Physics.gravity), -15f, 15f);
            lastVelocity = velocity;

            // Smoothed over about a tenth of a second, so a bump on the runway does not flash a trail.
            load = Mathf.Lerp(load, measured, 1f - Mathf.Exp(-Time.fixedDeltaTime / 0.1f));
        }

        private void LateUpdate()
        {
            float strength = plane.enabled && plane.ForwardSpeed > minSpeed
                ? Mathf.InverseLerp(startLoad, fullLoad, Mathf.Abs(load))
                : 0f;

            foreach (TrailRenderer trail in trails)
            {
                trail.emitting = strength > 0f;
                trail.widthMultiplier = Mathf.Lerp(0.3f, 1f, strength);
            }
        }

        /// <summary>
        /// The load factor in g along the plane's up axis: what the pilot feels pressing them into
        /// the seat. 1 g in level flight, 0 in free fall. Public and static to be checked without Unity.
        /// </summary>
        public static float LoadFactor(Vector3 velocityChange, float deltaTime, Vector3 up, Vector3 gravity)
        {
            if (deltaTime <= 0f)
            {
                return 1f;
            }

            Vector3 acceleration = velocityChange / deltaTime;

            // The wings carry everything but gravity: acceleration minus gravity, along the plane's up.
            return Vector3.Dot(acceleration - gravity, up) / gravity.magnitude;
        }

        private TrailRenderer Trail(string trailName, Vector3 localPosition)
        {
            var go = new GameObject(trailName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;

            var trail = go.AddComponent<TrailRenderer>();
            trail.time = trailTime;
            trail.minVertexDistance = 1.5f;
            trail.startWidth = 0.35f;
            trail.endWidth = 1.2f;
            trail.emitting = false;
            trail.sharedMaterial = vaporMaterial;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.92f, 0.95f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.08f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = fade;
            return trail;
        }
    }
}
