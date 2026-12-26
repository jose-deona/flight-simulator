using System;
using System.Collections.Generic;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Health of a plane (or anything else that loses health when hit).
    /// It only keeps the numbers and raises events; what happens on damage or death
    /// (HUD, sound, explosion, score) is up to whoever listens to <see cref="Damaged"/>
    /// and <see cref="Died"/>, so this class never needs to know about them.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable, IRespawnable
    {
        [SerializeField] private HealthStats stats;

        private static readonly List<Health> active = new List<Health>();

        /// <summary>
        /// Every enabled Health in the scene (planes), so targeting can go through them
        /// without searching the whole scene every frame. Buildings are not in it: they
        /// take damage through <see cref="IDamageable"/> but are not targets to lock on to.
        /// </summary>
        public static IReadOnlyList<Health> Active => active;

        /// <summary>Raised after taking damage, with the damage actually taken.</summary>
        public event Action<Health, float> Damaged;

        /// <summary>Raised once, when the health reaches zero.</summary>
        public event Action<Health> Died;

        /// <summary>Maximum health, or 0 when no stats are assigned (the component then disables itself).</summary>
        public float MaxHealth => stats != null ? stats.MaxHealth : 0f;

        public float CurrentHealth { get; private set; }

        /// <summary>From 0 (dead) to 1 (full), handy for health bars. 0 without stats, so a bar never throws.</summary>
        public float Fraction => MaxHealth > 0f ? CurrentHealth / MaxHealth : 0f;

        public bool IsDead => CurrentHealth <= 0f;

        /// <summary>While true every hit is ignored, for example for a moment after respawning.</summary>
        public bool IsInvulnerable { get; set; }

        /// <summary>
        /// Who to tell about a hit (damage, point and source) when the health of this plane is kept
        /// somewhere else, as with the planes of the other players online. Then a hit takes nothing away
        /// here, and what is left arrives through <see cref="Show"/>. Null for a plane that keeps its own.
        /// </summary>
        public Action<float, Vector3, GameObject> KeptElsewhere { get; set; }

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

        private void OnEnable()
        {
            active.Add(this);
        }

        private void OnDisable()
        {
            active.Remove(this);
        }

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            active.Clear();
        }

        /// <summary>A respawned plane comes back with full health and nobody to blame for the last hit.</summary>
        public void OnRespawn()
        {
            CurrentHealth = MaxHealth;
            LastDamageSource = null;
        }

        /// <summary>
        /// Sets the health of a plane that is <see cref="KeptElsewhere"/>, as a fraction of the maximum. It
        /// raises no events: whoever keeps the health also says when the plane goes down.
        /// </summary>
        public void Show(float fraction)
        {
            CurrentHealth = MaxHealth * Mathf.Clamp01(fraction);
        }

        public void TakeDamage(float amount, Vector3 point, GameObject source)
        {
            // Written this way round it also leaves out a damage that is not a number.
            if (!enabled || IsDead || IsInvulnerable || !(amount > 0f))
            {
                return;
            }

            if (KeptElsewhere != null)
            {
                KeptElsewhere(amount, point, source);
                Damaged?.Invoke(this, amount);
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
