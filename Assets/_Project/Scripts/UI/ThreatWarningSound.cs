using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Warning beeps for the player, read from the plane's <see cref="ThreatWarning"/>:
    /// a slow beep while someone is locking on, a faster one once locked, and beeps that speed up
    /// as an incoming missile gets closer, until they are almost continuous: time to drop flares.
    /// The beep is generated from code, so no audio file is needed. Only the player's plane
    /// needs this component; the AI reads the ThreatWarning directly.
    /// </summary>
    [RequireComponent(typeof(ThreatWarning), typeof(PlaneController))]
    public class ThreatWarningSound : MonoBehaviour
    {
        private const int SampleRate = 44100;

        [Header("Beep")]
        [Tooltip("Pitch of the beep, in hertz.")]
        [SerializeField, Range(200f, 4000f)] private float frequency = 1400f;

        [Tooltip("Length of one beep, in seconds.")]
        [SerializeField, Range(0.02f, 0.3f)] private float beepLength = 0.06f;

        [SerializeField, Range(0f, 1f)] private float volume = 0.35f;

        [Header("Lock")]
        [Tooltip("Seconds between beeps while someone is locking on.")]
        [SerializeField, Min(0.05f)] private float lockingInterval = 1f;

        [Tooltip("Seconds between beeps once someone has locked on.")]
        [SerializeField, Min(0.05f)] private float lockedInterval = 0.5f;

        [Header("Missile")]
        [Tooltip("Seconds between beeps when the missile is at the far distance or beyond.")]
        [SerializeField, Min(0.05f)] private float missileFarInterval = 0.6f;

        [Tooltip("Seconds between beeps when the missile is at the near distance or closer.")]
        [SerializeField, Min(0.02f)] private float missileNearInterval = 0.07f;

        [Tooltip("Distance (m) at which the missile beeps start speeding up.")]
        [SerializeField, Min(1f)] private float missileFarDistance = 1500f;

        [Tooltip("Distance (m) at which the beeps are at their fastest.")]
        [SerializeField, Min(1f)] private float missileNearDistance = 200f;

        private ThreatWarning threats;
        private PlaneController plane;
        private AudioSource speaker;
        private float nextBeepTime;

        private void Awake()
        {
            threats = GetComponent<ThreatWarning>();
            plane = GetComponent<PlaneController>();

            // A 2D source: the warning sounds the same whatever the camera, like a cockpit speaker.
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 0f;
            speaker.clip = CreateBeep(frequency, beepLength);
        }

        private void Update()
        {
            float interval = BeepInterval();
            if (interval <= 0f || Time.time < nextBeepTime)
            {
                return;
            }

            // A missile warning sounds a little higher than a lock, so the two can be told apart.
            speaker.pitch = threats.IncomingMissiles > 0 ? 1.25f : 1f;
            speaker.PlayOneShot(speaker.clip, volume);
            nextBeepTime = Time.time + interval;
        }

        /// <summary>Seconds until the next beep, or 0 when nothing is threatening the plane.</summary>
        private float BeepInterval()
        {
            // A crashed plane (flight model off) has nothing left to warn about.
            if (!plane.enabled)
            {
                return 0f;
            }

            if (threats.IncomingMissiles > 0)
            {
                float closeness = Mathf.InverseLerp(missileFarDistance, missileNearDistance, threats.ClosestMissileDistance);
                return Mathf.Lerp(missileFarInterval, missileNearInterval, closeness);
            }

            if (threats.IsLocked)
            {
                return lockedInterval;
            }

            return threats.IsBeingLocked ? lockingInterval : 0f;
        }

        /// <summary>A short sine tone with a quick fade in and out, so it does not click.</summary>
        private static AudioClip CreateBeep(float hertz, float seconds)
        {
            int length = Mathf.Max(1, Mathf.RoundToInt(SampleRate * seconds));
            var samples = new float[length];
            int fade = Mathf.Max(1, length / 10);
            for (int i = 0; i < length; i++)
            {
                float envelope = Mathf.Min(1f, Mathf.Min(i, length - 1 - i) / (float)fade);
                samples[i] = Mathf.Sin(2f * Mathf.PI * hertz * i / SampleRate) * envelope;
            }

            AudioClip clip = AudioClip.Create("ThreatBeep", length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
