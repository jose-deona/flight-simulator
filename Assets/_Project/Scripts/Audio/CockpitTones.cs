using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Audio
{
    /// <summary>
    /// Tones in the player's headset, like in a real fighter: the missile seeker growls while it
    /// locks on to a target (louder and higher as the lock builds up), turns into a steady high
    /// tone once locked, and a pulsing horn warns of a stall. They are 2D sounds, the same
    /// whatever the camera. Only the player's plane needs this component.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class CockpitTones : MonoBehaviour
    {
        [Tooltip("The player's lock. Taken from this plane if left empty.")]
        [SerializeField] private TargetLock targetLock;

        [SerializeField, Range(0f, 1f)] private float growlVolume = 0.22f;
        [SerializeField, Range(0f, 1f)] private float lockVolume = 0.2f;
        [SerializeField, Range(0f, 1f)] private float stallVolume = 0.3f;

        private PlaneController plane;
        private AudioSource growl;
        private AudioSource lockTone;
        private AudioSource stallHorn;

        private void Awake()
        {
            if (!SoundPlayer.HasListener)
            {
                // Nobody to hear it (the training scene): build no sources at all.
                enabled = false;
                return;
            }

            plane = GetComponent<PlaneController>();
            if (targetLock == null)
            {
                targetLock = GetComponent<TargetLock>();
            }

            growl = CreateTone(SoundSynth.SeekerGrowl);
            lockTone = CreateTone(SoundSynth.LockTone);
            stallHorn = CreateTone(SoundSynth.StallHorn);
        }

        private void Update()
        {
            bool flying = plane.enabled;
            bool locked = flying && targetLock != null && targetLock.IsLocked;
            bool seeking = flying && targetLock != null && !locked && targetLock.Candidate != null;
            float progress = targetLock != null ? targetLock.LockProgress : 0f;

            growl.pitch = Mathf.Lerp(0.9f, 1.15f, progress);
            Fade(growl, seeking ? growlVolume * Mathf.Lerp(0.4f, 1f, progress) : 0f);
            Fade(lockTone, locked ? lockVolume : 0f);
            Fade(stallHorn, flying && plane.IsStalled ? stallVolume : 0f);
        }

        private AudioSource CreateTone(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.priority = 32;
            return source;
        }

        /// <summary>Moves the volume quickly towards <paramref name="target"/>, without clicks, and only plays when heard.</summary>
        private static void Fade(AudioSource source, float target)
        {
            source.volume = Mathf.MoveTowards(source.volume, target, Time.deltaTime * 4f);
            if (source.volume > 0f && !source.isPlaying)
            {
                source.Play();
            }
            else if (source.volume <= 0f && source.isPlaying)
            {
                source.Stop();
            }
        }
    }
}
