using System;
using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Health of a plane (or anything else that loses health when hit).
    /// It only keeps the numbers and raises events; what happens on damage or death
    /// (HUD, sound, explosion, score) is up to whoever listens to <see cref="Damaged"/>
    /// and <see cref="Died"/>, so this class never needs to know about them.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField] private HealthStats stats;

        /// <summary>Raised after taking damage, with the damage actually taken.</summary>
        public event Action<Health, float> Damaged;

        /// <summary>Raised once, when the health reaches zero.</summary>
        public event Action<Health> Died;

        public float MaxHealth => stats.MaxHealth;

        public float CurrentHealth { get; private set; }

        /// <summary>From 0 (dead) to 1 (full), handy for health bars.</summary>
        public float Fraction => CurrentHealth / MaxHealth;

        public bool IsDead => CurrentHealth <= 0f;

        /// <summary>What dealt the last damage, or null. Lets listeners of <see cref="Died"/> know who caused it.</summary>
        public GameObject LastDamageSource { get; private set; }

        private void Awake()
        {
            if (stats == null)
            {
                Debug.LogError($"{name}: Health has no HealthStats assigned.", this);
                enabled = false;
                return;
            }

            CurrentHealth = stats.MaxHealth;
        }

        public void TakeDamage(float amount, Vector3 point, GameObject source)
        {
            if (!enabled || IsDead || amount <= 0f)
            {
                return;
            }

            float taken = Mathf.Min(amount, CurrentHealth);
            CurrentHealth -= taken;
            LastDamageSource = source;
            Damaged?.Invoke(this, taken);

            if (IsDead)
            {
                Died?.Invoke(this);
            }
        }
    }
}
