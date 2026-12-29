using System.Collections.Generic;
using FlightSimulator.Settings;
using UnityEngine;

namespace FlightSimulator.Sky
{
    /// <summary>
    /// Fills the sky with cumulus clouds, a different sky every match unless a seed is fixed, and
    /// lets the planes fly through them. Each cloud is a heap of soft puffs (<see cref="CloudShape"/>)
    /// drawn by one particle system that never emits: the puffs are placed once and drift with the
    /// wind. They are lit like the time of day (<see cref="TimeOfDay"/>, when it is on the same
    /// object): bright on top and on the side facing the sun, shaded at the base.
    ///
    /// When the camera enters a cloud, the haze thickens and turns the colour of the cloud, so the
    /// world whites out around the plane while the cockpit stays clear, and clears again on the way
    /// out. <see cref="CameraInCloud"/> tells how deep in the camera is, for anything else that wants
    /// to react.
    /// </summary>
    public class CloudField : MonoBehaviour
    {
        [Tooltip("Soft particle material with soft particles and camera fading on (CloudPuff).")]
        [SerializeField] private Material cloudMaterial;

        [Tooltip("A different sky every match. Off: always the sky of Seed.")]
        [SerializeField] private bool randomSeed = true;

        [SerializeField] private int seed = 1;

        [SerializeField, Min(0)] private int cloudCount = 60;

        [Tooltip("Width of the square the clouds are scattered over, centred on this object (m).")]
        [SerializeField, Min(100f)] private float areaSize = 7000f;

        [Tooltip("Lowest and highest cloud base (m). The fighting happens below, up to about 350 m.")]
        [SerializeField] private Vector2 baseAltitude = new Vector2(420f, 620f);

        [Tooltip("Smallest and largest cloud radius (m).")]
        [SerializeField] private Vector2 cloudRadius = new Vector2(150f, 380f);

        [Tooltip("Opacity of a single puff. Many overlap, so the middle of a cloud is solid.")]
        [SerializeField, Range(0f, 1f)] private float puffOpacity = 0.7f;

        [Tooltip("Speed the clouds drift at (m/s).")]
        [SerializeField, Min(0f)] private float windSpeed = 2f;

        [Tooltip("Compass direction the wind blows towards, in degrees: 0 towards +z, 90 towards +x.")]
        [SerializeField] private float windHeading = 60f;

        [Tooltip("Haze density deep inside a cloud. Thick enough to hide the ground a hundred metres away.")]
        [SerializeField, Min(0f)] private float whiteOutDensity = 0.012f;

        [Tooltip("Seconds the white-out takes to come and to clear.")]
        [SerializeField, Min(0.01f)] private float whiteOutTime = 0.3f;

        private readonly List<Cloud> clouds = new List<Cloud>();
        private Material material;
        private Texture2D puffTexture;
        private ParticleSystem puffs;
        private Color clearFogColor;
        private float clearFogDensity;
        private Color cloudFogColor;
        private bool fogTouched;

        /// <summary>How deep the camera is inside a cloud, eased: 0 in the clear, 1 deep inside.</summary>
        public float CameraInCloud { get; private set; }

        /// <summary>The clouds, relative to this object (which drifts with the wind).</summary>
        public IReadOnlyList<Cloud> Clouds => clouds;

        private void Start()
        {
            if (cloudMaterial == null)
            {
                Debug.LogError($"{name}: CloudField needs the cloud material.", this);
                enabled = false;
                return;
            }

            // TimeOfDay has set the haze in its Awake; this is the clear-air haze to come back to.
            clearFogColor = RenderSettings.fogColor;
            clearFogDensity = RenderSettings.fogDensity;

            TimeOfDay day = GetComponent<TimeOfDay>();
            Color light = day != null ? day.Look.cloudLight : Color.white;
            Color shadow = day != null ? day.Look.cloudShadow : new Color(0.62f, 0.66f, 0.74f);
            Vector3 towardSun = day != null ? day.TowardSun
                : RenderSettings.sun != null ? -RenderSettings.sun.transform.forward : Vector3.up;
            cloudFogColor = Color.Lerp(shadow, light, 0.6f);

            int skySeed = MatchWorld.SeedFor(WorldPart.Clouds) ?? (randomSeed ? Random.Range(int.MinValue, int.MaxValue) : seed);
            clouds.Clear();
            clouds.AddRange(CloudShape.Scatter(skySeed, cloudCount, areaSize, baseAltitude, cloudRadius));

            var rng = new System.Random(skySeed ^ 0x5bd1e995);
            var layout = new List<Puff>();
            foreach (Cloud cloud in clouds)
            {
                CloudShape.AddPuffs(cloud, rng, towardSun, layout);
            }

            puffTexture = PuffTexture.Create();
            material = new Material(cloudMaterial) { name = "Clouds" };
            material.SetTexture("_BaseMap", puffTexture);
            puffs = CreatePuffs(layout, light, shadow, rng);
        }

        private void LateUpdate()
        {
            Vector3 wind = Quaternion.Euler(0f, windHeading, 0f) * Vector3.forward;
            transform.position += wind * (windSpeed * Time.deltaTime);

            Camera view = Camera.main;
            float inside = view != null ? CloudShape.InsideAny(view.transform.position - transform.position, clouds) : 0f;
            CameraInCloud = Mathf.MoveTowards(CameraInCloud, inside, Time.deltaTime / whiteOutTime);

            // Leave the haze alone in the clear, so anything else may still change it.
            if (CameraInCloud > 0f || fogTouched)
            {
                RenderSettings.fogColor = Color.Lerp(clearFogColor, cloudFogColor, CameraInCloud);
                RenderSettings.fogDensity = Mathf.Lerp(clearFogDensity, whiteOutDensity, CameraInCloud);
                fogTouched = CameraInCloud > 0f;
            }
        }

        private void OnDestroy()
        {
            if (fogTouched)
            {
                RenderSettings.fogColor = clearFogColor;
                RenderSettings.fogDensity = clearFogDensity;
            }

            if (material != null)
            {
                Destroy(material);
            }

            if (puffTexture != null)
            {
                Destroy(puffTexture);
            }
        }

        private ParticleSystem CreatePuffs(List<Puff> layout, Color light, Color shadow, System.Random rng)
        {
            var holder = new GameObject("Cloud Puffs");
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            const float forever = 1e7f;
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = forever;
            main.startSpeed = 0f;
            main.maxParticles = layout.Count;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            // Each puff keeps one of the pictures of the texture, picked by its seed.
            var pictures = system.textureSheetAnimation;
            pictures.enabled = true;
            pictures.numTilesX = PuffTexture.Columns;
            pictures.numTilesY = PuffTexture.Columns;
            pictures.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            pictures.frameOverTime = 0f;

            var renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            // Turned to the camera but kept upright, so the darker bottom of a puff stays down
            // when the plane rolls.
            renderer.alignment = ParticleSystemRenderSpace.Facing;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.minParticleSize = 0f;
            renderer.maxParticleSize = 50f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var particles = new ParticleSystem.Particle[layout.Count];
            for (int i = 0; i < layout.Count; i++)
            {
                Puff puff = layout[i];
                particles[i] = new ParticleSystem.Particle
                {
                    position = puff.Position,
                    startSize = puff.Size,
                    startColor = PuffColour(puff, light, shadow, puffOpacity),
                    rotation = (float)(rng.NextDouble() * 30.0 - 15.0),
                    randomSeed = (uint)rng.Next(1, int.MaxValue),
                    startLifetime = forever,
                    remainingLifetime = forever,
                };
            }

            system.Play();
            system.SetParticles(particles, particles.Length);
            return system;
        }

        /// <summary>
        /// Colour of a puff: shaded at the base of its cloud, lit on top, and brighter on the
        /// side facing the sun. Public and static so it can be checked without Unity.
        /// </summary>
        public static Color PuffColour(Puff puff, Color light, Color shadow, float opacity)
        {
            float t = Mathf.Clamp01(0.25f + 1.3f * puff.Height01);
            Color colour = Color.Lerp(shadow, light, t) * (0.92f + 0.12f * puff.SunSide);
            colour.a = opacity;
            return colour;
        }
    }
}
