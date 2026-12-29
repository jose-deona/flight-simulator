using System;
using FlightSimulator.Settings;
using UnityEngine;

namespace FlightSimulator.Sky
{
    /// <summary>The times of day a match can be flown at.</summary>
    public enum DayTime
    {
        Morning,
        Noon,
        Afternoon,
        GoldenHour,
        Dusk,
    }

    /// <summary>How the sky, the sunlight, the haze and the clouds look at one time of day.</summary>
    [Serializable]
    public struct SkyLook
    {
        public DayTime time;

        [Tooltip("Height of the sun above the horizon, in degrees.")]
        public float sunElevation;

        [Tooltip("Compass direction the sun is in, in degrees: 0 towards +z, 90 towards +x.")]
        public float sunAzimuth;

        public Color sunColor;

        [Min(0f)] public float sunIntensity;

        [Tooltip("Colour and density of the haze (exponential squared fog).")]
        public Color fogColor;

        [Min(0f)] public float fogDensity;

        [Tooltip("Procedural sky: tint of the sky, thickness of the atmosphere (redder sunsets) and brightness.")]
        public Color skyTint;

        [Min(0f)] public float atmosphere;

        [Min(0f)] public float exposure;

        [Tooltip("Colour of the sunlit tops of the clouds and of their shaded bases.")]
        public Color cloudLight;

        public Color cloudShadow;

        [Tooltip("How much the light of the windows shows: 1 at night, close to 0 in full daylight.")]
        [Range(0f, 1f)] public float windowLight;
    }

    /// <summary>
    /// Sets the time of day for the match, a different one each match unless one is picked: turns
    /// and colours the sun, tints the procedural sky, sets the haze and refreshes the ambient light
    /// from the new sky. <see cref="CloudField"/> reads <see cref="Look"/> to light its clouds the
    /// same way. It changes only the scene's render settings, which Unity resets with the scene.
    /// </summary>
    public class TimeOfDay : MonoBehaviour
    {
        [Tooltip("The scene's directional light. RenderSettings.sun when left empty.")]
        [SerializeField] private Light sun;

        [Tooltip("Pick one of the looks at random for every match.")]
        [SerializeField] private bool randomTime = true;

        [Tooltip("Time of day when the pick is not random.")]
        [SerializeField] private DayTime time = DayTime.Noon;

        [SerializeField] private SkyLook[] looks = DefaultLooks();

        private Material skybox;

        /// <summary>The look in use for this match.</summary>
        public SkyLook Look { get; private set; }

        /// <summary>Unit direction from the ground to the sun.</summary>
        public Vector3 TowardSun => TowardSunFor(Look.sunElevation, Look.sunAzimuth);

        private void Awake()
        {
            if (looks == null || looks.Length == 0)
            {
                looks = DefaultLooks();
            }

            Look = PickLook();
            Apply(Look);
        }

        /// <summary>The look of the world picked from outside (<see cref="MatchWorld"/>), a random one, or the one set in the Inspector.</summary>
        private SkyLook PickLook()
        {
            int? worldSeed = MatchWorld.SeedFor(WorldPart.TimeOfDay);
            if (worldSeed.HasValue)
            {
                return looks[new System.Random(worldSeed.Value).Next(looks.Length)];
            }

            return randomTime ? looks[UnityEngine.Random.Range(0, looks.Length)] : Find(looks, time);
        }

        private void OnDestroy()
        {
            if (skybox != null)
            {
                Destroy(skybox);
            }
        }

        private void Apply(SkyLook look)
        {
            Light light = sun != null ? sun : RenderSettings.sun;
            if (light != null)
            {
                light.transform.rotation = Quaternion.LookRotation(-TowardSunFor(look.sunElevation, look.sunAzimuth));
                light.color = look.sunColor;
                light.intensity = look.sunIntensity;
            }

            RenderSettings.fogColor = look.fogColor;
            RenderSettings.fogDensity = look.fogDensity;

            // A copy of the scene's procedural sky, so the material asset itself is never changed.
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_SkyTint"))
            {
                skybox = new Material(RenderSettings.skybox);
                skybox.SetColor("_SkyTint", look.skyTint);
                skybox.SetFloat("_AtmosphereThickness", look.atmosphere);
                skybox.SetFloat("_Exposure", look.exposure);
                RenderSettings.skybox = skybox;
            }

            // The ambient light comes from the sky, so it follows the new one.
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>
        /// Unit direction from the ground to a sun <paramref name="elevation"/> degrees above the
        /// horizon, towards compass <paramref name="azimuth"/> (0 is +z, 90 is +x).
        /// </summary>
        public static Vector3 TowardSunFor(float elevation, float azimuth)
        {
            float el = elevation * Mathf.Deg2Rad;
            float az = azimuth * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
        }

        /// <summary>The look for <paramref name="time"/>, or the first one if there is none for it.</summary>
        public static SkyLook Find(SkyLook[] looks, DayTime time)
        {
            foreach (SkyLook look in looks)
            {
                if (look.time == time)
                {
                    return look;
                }
            }

            return looks[0];
        }

        /// <summary>
        /// The five looks. Noon keeps the sun and the haze the scene had before; the others lower
        /// the sun, warm its light and thicken the haze towards dusk.
        /// </summary>
        public static SkyLook[] DefaultLooks() => new[]
        {
            new SkyLook
            {
                time = DayTime.Morning, sunElevation = 16f, sunAzimuth = 95f,
                sunColor = new Color(1f, 0.87f, 0.74f), sunIntensity = 1.85f,
                fogColor = new Color(0.68f, 0.72f, 0.79f), fogDensity = 0.0004f,
                skyTint = new Color(0.5f, 0.5f, 0.5f), atmosphere = 1.1f, exposure = 1.2f,
                cloudLight = new Color(1f, 0.93f, 0.86f), cloudShadow = new Color(0.56f, 0.59f, 0.68f),
                windowLight = 0.08f,
            },
            new SkyLook
            {
                time = DayTime.Noon, sunElevation = 50f, sunAzimuth = 150f,
                sunColor = new Color(1f, 0.97f, 0.92f), sunIntensity = 2.5f,
                fogColor = new Color(0.62f, 0.70f, 0.80f), fogDensity = 0.00035f,
                skyTint = new Color(0.5f, 0.5f, 0.5f), atmosphere = 1f, exposure = 1.3f,
                cloudLight = new Color(1f, 1f, 1f), cloudShadow = new Color(0.62f, 0.66f, 0.74f),
                windowLight = 0.03f,
            },
            new SkyLook
            {
                time = DayTime.Afternoon, sunElevation = 30f, sunAzimuth = 215f,
                sunColor = new Color(1f, 0.93f, 0.83f), sunIntensity = 2.25f,
                fogColor = new Color(0.65f, 0.70f, 0.78f), fogDensity = 0.00035f,
                skyTint = new Color(0.5f, 0.5f, 0.5f), atmosphere = 1.05f, exposure = 1.25f,
                cloudLight = new Color(1f, 0.97f, 0.92f), cloudShadow = new Color(0.58f, 0.61f, 0.70f),
                windowLight = 0.05f,
            },
            new SkyLook
            {
                time = DayTime.GoldenHour, sunElevation = 8f, sunAzimuth = 245f,
                sunColor = new Color(1f, 0.72f, 0.46f), sunIntensity = 1.75f,
                fogColor = new Color(0.78f, 0.66f, 0.57f), fogDensity = 0.0004f,
                skyTint = new Color(0.5f, 0.5f, 0.5f), atmosphere = 1.3f, exposure = 1.2f,
                cloudLight = new Color(1f, 0.80f, 0.62f), cloudShadow = new Color(0.50f, 0.46f, 0.53f),
                windowLight = 0.45f,
            },
            new SkyLook
            {
                time = DayTime.Dusk, sunElevation = 2f, sunAzimuth = 260f,
                sunColor = new Color(1f, 0.52f, 0.30f), sunIntensity = 1f,
                fogColor = new Color(0.42f, 0.37f, 0.43f), fogDensity = 0.00045f,
                skyTint = new Color(0.5f, 0.5f, 0.5f), atmosphere = 1.6f, exposure = 1f,
                cloudLight = new Color(0.96f, 0.62f, 0.48f), cloudShadow = new Color(0.30f, 0.28f, 0.36f),
                windowLight = 1f,
            },
        };
    }
}
