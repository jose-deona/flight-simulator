using FlightSimulator.Combat;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Audio
{
    /// <summary>
    /// The weapons of a plane, heard in 3D: every cannon round, missile launches, the rocket motor
    /// of each missile while it flies (so a missile screaming past drops in pitch), flares and
    /// rounds striking the airframe. It only listens to the events of the plane's
    /// <see cref="MachineGun"/>, <see cref="MissileLauncher"/>, <see cref="FlareDispenser"/> and
    /// <see cref="Health"/>; any of them can be missing, as on the target drones.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class CombatSounds : MonoBehaviour
    {
        [Header("Cannon")]
        [SerializeField, Range(0f, 1f)] private float gunVolume = 0.55f;

        [Tooltip("Random change of pitch between rounds, so a burst does not sound like a machine.")]
        [SerializeField, Range(0f, 0.3f)] private float gunPitchVariation = 0.06f;

        [Header("Missiles")]
        [SerializeField, Range(0f, 1f)] private float launchVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float motorVolume = 0.8f;

        [Header("Flares and hits")]
        [SerializeField, Range(0f, 1f)] private float flareVolume = 0.6f;
        [SerializeField, Range(0f, 1f)] private float hitVolume = 0.7f;

        [Tooltip("Shortest time (s) between two hit sounds, so a long burst does not stack dozens of them.")]
        [SerializeField, Min(0f)] private float minHitInterval = 0.07f;

        [Header("Distance")]
        [SerializeField, Min(0.1f)] private float minDistance = 10f;
        [SerializeField, Min(1f)] private float maxDistance = 2500f;

        private MachineGun gun;
        private MissileLauncher launcher;
        private FlareDispenser flares;
        private Health health;
        private AudioSource gunSource;
        private AudioSource effectsSource;
        private float lastHitTime = float.NegativeInfinity;

        private void Awake()
        {
            if (!SoundPlayer.HasListener)
            {
                // Nobody to hear it (the training scene): build no sources at all.
                enabled = false;
                return;
            }

            gun = GetComponent<MachineGun>();
            launcher = GetComponent<MissileLauncher>();
            flares = GetComponent<FlareDispenser>();
            health = GetComponent<Health>();

            // Two sources: changing the pitch of every round must not change the other sounds.
            gunSource = SoundPlayer.AddSource(gameObject, SoundSynth.GunShot, false, minDistance, maxDistance);
            effectsSource = SoundPlayer.AddSource(gameObject, null, false, minDistance, maxDistance);
        }

        private void OnEnable()
        {
            if (gun != null)
            {
                gun.Fired += OnGunFired;
            }

            if (launcher != null)
            {
                launcher.Fired += OnMissileFired;
            }

            if (flares != null)
            {
                flares.Dropped += OnFlaresDropped;
            }

            if (health != null)
            {
                health.Damaged += OnDamaged;
            }
        }

        private void OnDisable()
        {
            if (gun != null)
            {
                gun.Fired -= OnGunFired;
            }

            if (launcher != null)
            {
                launcher.Fired -= OnMissileFired;
            }

            if (flares != null)
            {
                flares.Dropped -= OnFlaresDropped;
            }

            if (health != null)
            {
                health.Damaged -= OnDamaged;
            }
        }

        private void OnGunFired(MachineGun firedGun)
        {
            gunSource.pitch = 1f + Random.Range(-gunPitchVariation, gunPitchVariation);
            gunSource.PlayOneShot(SoundSynth.GunShot, gunVolume);
        }

        private void OnMissileFired(Missile missile)
        {
            effectsSource.PlayOneShot(SoundSynth.MissileLaunch, launchVolume);

            // The motor rides on the missile itself and stops when it explodes.
            AudioSource motor = SoundPlayer.AddSource(missile.gameObject, SoundSynth.RocketMotor, true, minDistance, maxDistance);
            motor.volume = motorVolume;
            motor.time = Random.value * motor.clip.length * 0.9f;
            motor.Play();
        }

        private void OnFlaresDropped(Combat.Flare flare)
        {
            effectsSource.PlayOneShot(SoundSynth.FlarePop, flareVolume);
        }

        private void OnDamaged(Health damaged, float amount)
        {
            if (Time.time - lastHitTime < minHitInterval)
            {
                return;
            }

            lastHitTime = Time.time;
            effectsSource.PlayOneShot(SoundSynth.BulletHit, hitVolume);
        }
    }
}
