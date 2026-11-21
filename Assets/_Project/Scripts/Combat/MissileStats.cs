using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Tuning of a kind of missile and of the launcher that carries it. An asset, so the
    /// player and later the enemies can carry different missiles with the same code.
    /// </summary>
    [CreateAssetMenu(fileName = "MissileStats", menuName = "Flight Simulator/Missile Stats")]
    public class MissileStats : ScriptableObject
    {
        [Header("Launcher")]
        [Tooltip("Missiles carried when full.")]
        [SerializeField, Min(1)] private int count = 4;

        [Tooltip("Seconds to get one missile back, while below the full count.")]
        [SerializeField, Min(0.1f)] private float reloadTime = 6f;

        [Header("Flight")]
        [Tooltip("Speed of the missile, in m/s. Faster than the planes, so it can catch them.")]
        [SerializeField, Min(1f)] private float speed = 320f;

        [Tooltip("How fast the missile can turn towards its target, in degrees per second.")]
        [SerializeField, Min(0f)] private float turnRate = 90f;

        [Tooltip("Seconds before a missile that hit nothing blows up on its own.")]
        [SerializeField, Min(0.1f)] private float lifetime = 8f;

        [Header("Decoys")]
        [Tooltip("Half-angle (degrees) of the cone ahead of the missile where it can see a decoy such as a flare.")]
        [SerializeField, Range(0f, 90f)] private float seekerAngle = 30f;

        [Tooltip("Chance (0 to 1) that each decoy seen in the cone draws the missile away from its target.")]
        [SerializeField, Range(0f, 1f)] private float decoyChance = 0.5f;

        [Header("Blast")]
        [Tooltip("Everything within this distance of the explosion takes damage, in metres.")]
        [SerializeField, Min(0.1f)] private float blastRadius = 25f;

        [Tooltip("Damage at the centre of the blast, falling to half at the edge. A plane has 100 health; a 30 m building takes 300.")]
        [SerializeField, Min(0f)] private float damage = 300f;

        [Header("Look")]
        [Tooltip("Material for the smoke trail and the explosion (URP Particles Unlit works).")]
        [SerializeField] private Material particleMaterial;

        [Tooltip("Size of the explosion compared with a plane crash.")]
        [SerializeField, Min(0.1f)] private float explosionScale = 0.7f;

        public int Count => count;
        public float ReloadTime => reloadTime;
        public float Speed => speed;
        public float TurnRate => turnRate;
        public float Lifetime => lifetime;
        public float SeekerAngle => seekerAngle;
        public float DecoyChance => decoyChance;
        public float BlastRadius => blastRadius;
        public float Damage => damage;
        public Material ParticleMaterial => particleMaterial;
        public float ExplosionScale => explosionScale;
    }
}
