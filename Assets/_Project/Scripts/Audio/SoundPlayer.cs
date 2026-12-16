using UnityEngine;

namespace FlightSimulator.Audio
{
    /// <summary>
    /// Plays sounds in the 3D world. Sounds fade with distance, change pitch with the Doppler
    /// effect when their source moves past the listener and, for far-away blasts, arrive late
    /// (sound covers about 343 m a second, so the flash of an explosion 1 km away comes 3 seconds
    /// before its boom) and duller, because the air soaks up the high frequencies first.
    /// </summary>
    public static class SoundPlayer
    {
        /// <summary>Speed of sound in air, in m/s.</summary>
        public const float SpeedOfSound = 343f;

        private static AudioListener listener;

        /// <summary>The scene's listener (on the player's camera), or null if there is none.</summary>
        public static AudioListener Listener
        {
            get
            {
                if (listener == null || !listener.isActiveAndEnabled)
                {
                    listener = Object.FindAnyObjectByType<AudioListener>();
                }

                return listener;
            }
        }

        /// <summary>
        /// True when the scene has someone to hear the sounds. The training scene has no listener,
        /// so the planes there skip their sounds instead of mixing dozens of sources nobody hears.
        /// </summary>
        public static bool HasListener => Listener != null;

        /// <summary>
        /// Adds a 3D source to <paramref name="host"/> that follows it and gets its Doppler shift.
        /// </summary>
        /// <param name="minDistance">Distance (m) within which the sound plays at full volume.</param>
        /// <param name="maxDistance">Distance (m) beyond which it stops getting quieter.</param>
        public static AudioSource AddSource(GameObject host, AudioClip clip, bool loop, float minDistance, float maxDistance)
        {
            var source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 1f;
            return source;
        }

        /// <summary>
        /// Plays <paramref name="clip"/> once at <paramref name="position"/> and removes it when done.
        /// The sound is delayed by its distance to the listener and muffled the farther away it is.
        /// </summary>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume, float pitch, float minDistance, float maxDistance)
        {
            var go = new GameObject($"Sound {clip.name}");
            go.transform.position = position;
            AudioSource source = AddSource(go, clip, false, minDistance, maxDistance);
            source.volume = volume;
            source.pitch = pitch;
            // Big one-off events should not be the voices Unity drops when too many sounds play.
            source.priority = 64;

            float delay = 0f;
            if (Listener != null)
            {
                float distance = Vector3.Distance(Listener.transform.position, position);
                delay = distance / SpeedOfSound;

                // 22 kHz (everything) up close, about 1.2 kHz from 3 km away.
                float farness = Mathf.InverseLerp(50f, 3000f, distance);
                go.AddComponent<AudioLowPassFilter>().cutoffFrequency = 22000f * Mathf.Pow(1200f / 22000f, farness);
            }

            source.PlayDelayed(delay);
            Object.Destroy(go, delay + clip.length / Mathf.Max(0.05f, pitch) + 0.1f);
        }
    }
}
