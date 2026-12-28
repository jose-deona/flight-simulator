using FlightSimulator.City;
using FlightSimulator.Combat;
using UnityEngine;

namespace FlightSimulator.Audio
{
    /// <summary>
    /// Sounds of the world around the planes: every explosion (missiles and crashes, through
    /// <see cref="ExplosionEffect.Spawned"/>) and every building that comes down. They are played
    /// with <see cref="SoundPlayer.PlayAt"/>, so a far-away blast is heard late and dull, the way
    /// it would be in real life. One per scene is enough.
    /// </summary>
    public class WorldSounds : MonoBehaviour
    {
        [Tooltip("City whose buildings are heard collapsing. Found in the scene if left empty.")]
        [SerializeField] private CityGenerator city;

        [Header("Explosions")]
        [SerializeField, Range(0f, 1f)] private float explosionVolume = 1f;
        [SerializeField, Min(0.1f)] private float explosionMinDistance = 40f;
        [SerializeField, Min(1f)] private float explosionMaxDistance = 4000f;

        [Header("Buildings")]
        [SerializeField, Range(0f, 1f)] private float collapseVolume = 1f;
        [SerializeField, Min(0.1f)] private float collapseMinDistance = 50f;
        [SerializeField, Min(1f)] private float collapseMaxDistance = 3000f;

        private void Awake()
        {
            if (!SoundPlayer.HasListener)
            {
                // Nobody to hear it (the training scene): build no sources at all.
                enabled = false;
                return;
            }

            SoundSynth.PrepareMatchSounds();

            if (city == null)
            {
                city = FindAnyObjectByType<CityGenerator>();
            }
        }

        private void OnEnable()
        {
            ExplosionEffect.Spawned += OnExplosion;
        }

        private void OnDisable()
        {
            ExplosionEffect.Spawned -= OnExplosion;
        }

        // The city builds itself in Awake, so its buildings are only there from Start on.
        private void Start()
        {
            if (city != null)
            {
                foreach (Building building in city.Buildings)
                {
                    building.Collapsed += OnCollapsed;
                }
            }
        }

        private void OnDestroy()
        {
            if (city != null)
            {
                foreach (Building building in city.Buildings)
                {
                    if (building != null)
                    {
                        building.Collapsed -= OnCollapsed;
                    }
                }
            }
        }

        private void OnExplosion(Vector3 position, float scale)
        {
            // Bigger blasts sound deeper and carry farther; no two sound exactly the same.
            float size = Mathf.Clamp(scale, 0.5f, 2f);
            float pitch = Mathf.Clamp(1f / Mathf.Sqrt(size), 0.7f, 1.25f) * Random.Range(0.93f, 1.07f);
            SoundPlayer.PlayAt(SoundSynth.Explosion, position, explosionVolume, pitch,
                               explosionMinDistance * size, explosionMaxDistance);
        }

        private void OnCollapsed(Building building)
        {
            float pitch = Random.Range(0.85f, 1.1f);
            SoundPlayer.PlayAt(SoundSynth.Collapse, building.transform.position, collapseVolume, pitch,
                               collapseMinDistance, collapseMaxDistance);
        }
    }
}
