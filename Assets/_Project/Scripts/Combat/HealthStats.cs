using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// How much damage something can take. Stored as an asset so the player plane and the
    /// enemy variants share the same <see cref="Health"/> code with different numbers.
    /// </summary>
    [CreateAssetMenu(fileName = "HealthStats", menuName = "Flight Simulator/Health Stats")]
    public class HealthStats : ScriptableObject
    {
        [Tooltip("Health when full. Each point of damage takes one away.")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;

        public float MaxHealth => maxHealth;
    }
}
