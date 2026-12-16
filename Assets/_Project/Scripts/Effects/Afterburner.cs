using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Effects
{
    /// <summary>
    /// The jet's exhaust: a faint flame at normal thrust and, near full throttle, the long
    /// afterburner flame with its shock diamonds, flickering. It follows the throttle with the
    /// same lag as the engine sound, so the flame grows as the engine spools up. With a light, the
    /// flame also lights up what is around it (worth it on the player's plane only).
    ///
    /// Everything is built in code: two shared meshes coloured by their vertices and one additive
    /// material without a texture.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class Afterburner : MonoBehaviour
    {
        private const int DiamondCount = 4;

        [Tooltip("Additive material without a texture (EffectGlow). The flame is coloured by its vertices.")]
        [SerializeField] private Material glowMaterial;

        [Header("Nozzle")]
        [Tooltip("Centre of the nozzle exit, in the plane's axes.")]
        [SerializeField] private Vector3 nozzle = new Vector3(0f, 0f, -4.5f);

        [Tooltip("Radius of the nozzle exit (m).")]
        [SerializeField, Min(0.05f)] private float nozzleRadius = 0.34f;

        [Header("Flame")]
        [Tooltip("Throttle above which the afterburner lights.")]
        [SerializeField, Range(0f, 1f)] private float afterburnerThrottle = 0.85f;

        [Tooltip("Length of the flame at full throttle without afterburner (m).")]
        [SerializeField, Min(0f)] private float dryLength = 1.6f;

        [Tooltip("Length of the afterburner flame at full throttle (m).")]
        [SerializeField, Min(0f)] private float afterburnerLength = 6.5f;

        [Tooltip("Seconds the engine takes to follow the throttle, as in EngineSound.")]
        [SerializeField, Min(0.01f)] private float spoolTime = 1.5f;

        [Tooltip("How much the flame's length flickers (fraction).")]
        [SerializeField, Range(0f, 0.5f)] private float flicker = 0.12f;

        [Header("Light")]
        [Tooltip("Adds a light that the afterburner turns on. Costly with many planes: for the player.")]
        [SerializeField] private bool castLight;

        [Tooltip("Intensity of that light with the afterburner fully lit.")]
        [SerializeField, Min(0f)] private float lightIntensity = 6f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private PlaneController plane;
        private Transform flame;
        private Transform[] diamonds;
        private Renderer[] renderers;
        private Light glow;
        private MaterialPropertyBlock block;
        private float spool;
        private float seed;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            seed = Random.value * 100f;
            block = new MaterialPropertyBlock();

            var root = new GameObject("Exhaust").transform;
            root.SetParent(transform, false);
            root.localPosition = nozzle;

            flame = Part(root, "Flame", GlowMesh.Flame);
            diamonds = new Transform[DiamondCount];
            for (int i = 0; i < DiamondCount; i++)
            {
                diamonds[i] = Part(root, $"Shock Diamond {i + 1}", GlowMesh.Diamond);
            }

            renderers = root.GetComponentsInChildren<Renderer>();

            if (castLight)
            {
                glow = new GameObject("Exhaust Light").AddComponent<Light>();
                glow.transform.SetParent(root, false);
                glow.transform.localPosition = new Vector3(0f, 0f, -1.5f);
                glow.type = LightType.Point;
                glow.color = new Color(1f, 0.55f, 0.25f);
                glow.range = 25f;
                glow.shadows = LightShadows.None;
            }
        }

        private void OnEnable()
        {
            // Start at the current throttle, so a plane spawned in the air is not spooling up.
            spool = plane.Input.Throttle;
        }

        private void LateUpdate()
        {
            // No flame once the plane is down (its flight model is off) or with time frozen.
            bool running = plane.enabled;
            spool = Mathf.MoveTowards(spool, running ? plane.Input.Throttle : 0f, Time.deltaTime / spoolTime);

            float burner = BurnerAmount(spool, afterburnerThrottle);
            float dry = Mathf.Clamp01(spool / Mathf.Max(0.01f, afterburnerThrottle));

            // Flicker: two noises at different speeds, stronger with the afterburner.
            float time = Time.time * 18f + seed;
            float noise = (Mathf.PerlinNoise(time, seed) - 0.5f) + 0.5f * (Mathf.PerlinNoise(seed, time * 2.3f) - 0.5f);
            float length = Mathf.Lerp(dryLength * dry, afterburnerLength, burner) * (1f + noise * flicker * (0.4f + burner));
            float width = nozzleRadius * 2f * Mathf.Lerp(0.75f, 1.05f, burner);

            bool visible = running && length > 0.05f;
            foreach (Renderer part in renderers)
            {
                part.enabled = visible;
            }

            if (visible)
            {
                flame.localScale = new Vector3(width, width, length);

                // Dry thrust is a faint, see-through heat; the afterburner is bright.
                float brightness = Mathf.Lerp(0.25f * dry, 1f, burner);
                SetBrightness(flame, brightness);

                for (int i = 0; i < DiamondCount; i++)
                {
                    // The diamonds sit a nozzle-width apart and fade towards the tip.
                    float along = (i + 0.6f) * width * 1.15f;
                    float fade = burner * Mathf.Clamp01(1f - along / Mathf.Max(0.01f, length * 0.8f));
                    float size = width * Mathf.Lerp(0.55f, 0.3f, i / (float)DiamondCount);
                    diamonds[i].localPosition = new Vector3(0f, 0f, -along);
                    diamonds[i].localScale = new Vector3(size, size, size * 1.6f);
                    diamonds[i].gameObject.SetActive(fade > 0.01f);
                    SetBrightness(diamonds[i], fade * (0.85f + 0.3f * noise));
                }
            }

            if (glow != null)
            {
                glow.enabled = visible && burner > 0.01f;
                glow.intensity = lightIntensity * burner * (1f + noise * 0.5f);
            }
        }

        /// <summary>
        /// How lit the afterburner is, from 0 at <paramref name="threshold"/> to 1 at full throttle.
        /// Public and static so it can be checked without Unity.
        /// </summary>
        public static float BurnerAmount(float throttle, float threshold)
        {
            if (threshold >= 1f)
            {
                return 0f;
            }

            return Mathf.Clamp01((throttle - threshold) / (1f - threshold));
        }

        private void SetBrightness(Transform part, float brightness)
        {
            var renderer = part.GetComponent<Renderer>();
            renderer.GetPropertyBlock(block);
            block.SetColor(BaseColor, new Color(brightness, brightness, brightness, 1f));
            renderer.SetPropertyBlock(block);
        }

        private Transform Part(Transform parent, string partName, Mesh mesh)
        {
            var part = new GameObject(partName);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = glowMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return part.transform;
        }
    }
}
