using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Tuning of a gun. Stored as an asset so the player and the enemies share the same
    /// <see cref="MachineGun"/> code with different numbers, tweakable in the Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponStats", menuName = "Flight Simulator/Weapon Stats")]
    public class WeaponStats : ScriptableObject
    {
        [Header("Firing")]
        [Tooltip("Rounds per second while the trigger is held.")]
        [SerializeField, Min(0.1f)] private float fireRate = 15f;

        [Tooltip("Random deviation of each round from the gun's direction, in degrees.")]
        [SerializeField, Range(0f, 10f)] private float spread = 0.6f;

        [Header("Rounds")]
        [Tooltip("Damage each round deals to whatever it hits.")]
        [SerializeField, Min(0f)] private float damage = 8f;

        [Tooltip("Speed of a round relative to the plane, in m/s.")]
        [SerializeField, Min(1f)] private float bulletSpeed = 900f;

        [Tooltip("Distance a round flies before it disappears, in metres.")]
        [SerializeField, Min(1f)] private float range = 1200f;

        [Header("Heat")]
        [Tooltip("Heat each round adds, as a fraction of the maximum (1). It cools at the same time, so continuous fire heats by rounds/s x this - cooling: with 15 rounds/s, 0.06 and a cooling of 0.5 that is 0.4 a second, about 2.5 s to overheat.")]
        [SerializeField, Range(0f, 1f)] private float heatPerRound = 0.06f;

        [Tooltip("Heat lost per second, as a fraction of the maximum. Short bursts cool down before the next one.")]
        [SerializeField, Min(0f)] private float coolingPerSecond = 0.5f;

        [Tooltip("Seconds the gun stays blocked once it overheats. It keeps cooling meanwhile.")]
        [SerializeField, Min(0f)] private float overheatLockout = 2.5f;

        [Header("Tracer")]
        [Tooltip("Length of the visible tracer line, in metres.")]
        [SerializeField, Min(0.1f)] private float tracerLength = 40f;

        [Tooltip("Width of the tracer line, in metres.")]
        [SerializeField, Min(0.01f)] private float tracerWidth = 1f;

        [Tooltip("Colour of the tracer.")]
        [SerializeField] private Color tracerColour = new Color(1f, 0.85f, 0.3f);

        [Tooltip("Material of the tracer line (an unlit particle material works well).")]
        [SerializeField] private Material tracerMaterial;

        public float FireRate => fireRate;
        public float Spread => spread;
        public float Damage => damage;
        public float BulletSpeed => bulletSpeed;
        public float Range => range;

        /// <summary>Seconds a round lives before it is returned to the pool.</summary>
        public float Lifetime => range / bulletSpeed;

        public float HeatPerRound => heatPerRound;
        public float CoolingPerSecond => coolingPerSecond;
        public float OverheatLockout => overheatLockout;

        public float TracerLength => tracerLength;
        public float TracerWidth => tracerWidth;
        public Color TracerColour => tracerColour;
        public Material TracerMaterial => tracerMaterial;
    }
}
