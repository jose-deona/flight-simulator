using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// How buildings break apart: how hard they must be hit and what the debris looks like.
    /// Shared by every building of a city through the CityGenerator, and tweakable in the
    /// Inspector without touching code.
    /// </summary>
    [CreateAssetMenu(fileName = "DebrisSettings", menuName = "Flight Simulator/Debris Settings")]
    public class DebrisSettings : ScriptableObject
    {
        [Header("Impact")]
        [Tooltip("Relative speed (m/s) an impact needs to bring a building down. Slower touches, like scraping a roof, do nothing.")]
        [SerializeField, Min(0f)] private float minImpactSpeed = 25f;

        [Header("Damage")]
        [Tooltip("Damage a building can take per metre of height before it collapses, so taller buildings take more hits.")]
        [SerializeField, Min(0.1f)] private float healthPerMetre = 10f;

        [Header("Chunks")]
        [Tooltip("Rough edge length of one debris chunk, in metres. The building is cut into a grid of chunks this size.")]
        [SerializeField, Min(1f)] private float chunkSize = 8f;

        [Tooltip("Upper limit of chunks per building, so a skyscraper does not spawn hundreds of rigidbodies. Chunks grow to stay under it.")]
        [SerializeField, Min(1)] private int maxChunks = 60;

        [Tooltip("Mass of the debris per cubic metre, in kg. Buildings are mostly empty, so this is far below solid concrete.")]
        [SerializeField, Min(1f)] private float density = 60f;

        [Header("Motion")]
        [Tooltip("Fraction of the impact speed passed on to the debris, pushing it away from the impact.")]
        [SerializeField, Range(0f, 1f)] private float impactTransfer = 0.3f;

        [Tooltip("Random extra speed (m/s) outwards from the centre of the building, so the chunks spread.")]
        [SerializeField, Min(0f)] private float spreadSpeed = 6f;

        [Tooltip("Seconds before the debris is removed.")]
        [SerializeField, Min(0.1f)] private float lifetime = 8f;

        public float MinImpactSpeed => minImpactSpeed;
        public float HealthPerMetre => healthPerMetre;
        public float ChunkSize => chunkSize;
        public int MaxChunks => maxChunks;
        public float Density => density;
        public float ImpactTransfer => impactTransfer;
        public float SpreadSpeed => spreadSpeed;
        public float Lifetime => lifetime;
    }
}
