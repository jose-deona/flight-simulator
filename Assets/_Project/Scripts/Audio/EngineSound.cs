using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Audio
{
    /// <summary>
    /// The sound of a plane in flight, in three 3D layers: the turbine whine, the roar of the
    /// exhaust and the wind over the airframe. Every plane has it, so enemies can be heard coming,
    /// and passing by drops their pitch with the Doppler effect.
    ///
    /// The turbine follows the throttle with a lag, like a real engine spooling up and down. The
    /// wind grows with the airspeed and gets brighter, with slow gusts. When the listener is inside
    /// the plane (the cockpit view), the engine sounds muffled by the canopy. A crashed plane
    /// fades out; a respawned one starts again.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class EngineSound : MonoBehaviour
    {
        [Header("Engine")]
        [SerializeField, Range(0f, 1f)] private float engineVolume = 0.7f;

        [Tooltip("Pitch of the turbine at idle and at full throttle (1 = as recorded).")]
        [SerializeField] private Vector2 turbinePitch = new Vector2(0.55f, 1.35f);

        [Tooltip("Seconds the engine takes to follow most of a throttle change.")]
        [SerializeField, Min(0.01f)] private float spoolTime = 1.2f;

        [Header("Wind")]
        [SerializeField, Range(0f, 1f)] private float windVolume = 0.6f;

        [Tooltip("Airspeed (m/s) at which the wind is at its loudest.")]
        [SerializeField, Min(1f)] private float fullWindSpeed = 130f;

        [Header("Distance")]
        [Tooltip("Distance (m) within which the plane plays at full volume.")]
        [SerializeField, Min(0.1f)] private float minDistance = 12f;

        [Tooltip("Distance (m) beyond which it stops getting quieter.")]
        [SerializeField, Min(1f)] private float maxDistance = 2000f;

        [Header("Cockpit")]
        [Tooltip("When the listener is closer than this (m) to the plane, it is inside the cockpit.")]
        [SerializeField, Min(0f)] private float cockpitRadius = 6f;

        [Tooltip("Highest frequency (Hz) that gets through the canopy.")]
        [SerializeField, Min(100f)] private float canopyCutoff = 1800f;

        private PlaneController plane;
        private AudioSource turbine;
        private AudioSource roar;
        private AudioSource wind;
        private AudioLowPassFilter turbineFilter;
        private AudioLowPassFilter roarFilter;
        private AudioLowPassFilter windFilter;

        private float spool;
        private float running;
        private float inside;
        private float gustSeed;

        private void Awake()
        {
            if (!SoundPlayer.HasListener)
            {
                // Nobody to hear it (the training scene): build no sources at all.
                enabled = false;
                return;
            }

            plane = GetComponent<PlaneController>();
            gustSeed = Random.value * 100f;

            turbine = CreateLayer("Turbine", SoundSynth.TurbineWhine, out turbineFilter);
            roar = CreateLayer("Roar", SoundSynth.EngineRumble, out roarFilter);
            wind = CreateLayer("Wind", SoundSynth.Wind, out windFilter);
        }

        private void OnEnable()
        {
            // Start every plane at its current throttle, so a plane spawned in the air does not spool up.
            spool = plane.Input.Throttle;
            running = plane.enabled ? 1f : 0f;
            foreach (AudioSource layer in new[] { turbine, roar, wind })
            {
                // A random start point, so eight planes with the same loop do not phase into one another.
                layer.time = Random.value * layer.clip.length * 0.9f;
                layer.Play();
            }
        }

        private void OnDisable()
        {
            if (turbine == null)
            {
                return;
            }

            turbine.Stop();
            roar.Stop();
            wind.Stop();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            bool flying = plane.enabled;

            spool = Follow(spool, flying ? plane.Input.Throttle : 0f, spoolTime, deltaTime);
            running = Follow(running, flying ? 1f : 0f, 0.4f, deltaTime);
            inside = Follow(inside, ListenerInside() ? 1f : 0f, 0.15f, deltaTime);

            turbine.pitch = Mathf.Lerp(turbinePitch.x, turbinePitch.y, spool);
            turbine.volume = engineVolume * running * Mathf.Lerp(0.3f, 1f, spool);
            roar.pitch = Mathf.Lerp(0.75f, 1.2f, spool);
            roar.volume = engineVolume * running * Mathf.Lerp(0.45f, 1f, spool * spool);

            // A crashed plane stops where it hit, so its wind dies away with the engine.
            float speed = flying ? Mathf.Max(0f, plane.ForwardSpeed) : 0f;
            float airflow = Mathf.Clamp01(speed / fullWindSpeed);
            float gust = 0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 0.6f, gustSeed);
            wind.volume = windVolume * airflow * airflow * gust;
            wind.pitch = Mathf.Lerp(0.75f, 1.3f, airflow);

            float canopy = Mathf.Lerp(22000f, canopyCutoff, inside);
            turbineFilter.cutoffFrequency = canopy;
            roarFilter.cutoffFrequency = canopy;
            windFilter.cutoffFrequency = Mathf.Min(Mathf.Lerp(700f, 9000f, airflow), Mathf.Lerp(22000f, canopyCutoff * 1.5f, inside));
        }

        /// <summary>A child object with one looping layer, so each layer gets its own filter.</summary>
        private AudioSource CreateLayer(string layerName, AudioClip clip, out AudioLowPassFilter filter)
        {
            var child = new GameObject($"{layerName} Sound");
            child.transform.SetParent(transform, false);
            AudioSource source = SoundPlayer.AddSource(child, clip, true, minDistance, maxDistance);
            source.volume = 0f;
            filter = child.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 22000f;
            return source;
        }

        private bool ListenerInside()
        {
            AudioListener listener = SoundPlayer.Listener;
            return listener != null && (listener.transform.position - transform.position).sqrMagnitude < cockpitRadius * cockpitRadius;
        }

        /// <summary>Moves <paramref name="value"/> towards <paramref name="target"/>, most of the way in <paramref name="time"/> seconds.</summary>
        private static float Follow(float value, float target, float time, float deltaTime)
        {
            return Mathf.Lerp(value, target, 1f - Mathf.Exp(-deltaTime / time));
        }
    }
}
