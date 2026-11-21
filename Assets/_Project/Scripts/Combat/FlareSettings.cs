using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Tuning of a flare dispenser and of the flares it drops. An asset, like the missile and gun
    /// stats, so the player and the AI can carry different dispensers with the same code.
    /// </summary>
    [CreateAssetMenu(fileName = "FlareSettings", menuName = "Flight Simulator/Flare Settings")]
    public class FlareSettings : ScriptableObject
    {
        [Header("Dispenser")]
        [Tooltip("Flares carried when full.")]
        [SerializeField, Min(1)] private int count = 6;

        [Tooltip("Seconds to get one flare back, while below the full count. Slow, so they are kept for when they matter.")]
        [SerializeField, Min(0.1f)] private float reloadTime = 10f;

        [Tooltip("Flares dropped by one press.")]
        [SerializeField, Min(1)] private int salvoSize = 2;

        [Tooltip("Seconds between the flares of one salvo, so they spread out behind the plane.")]
        [SerializeField, Min(0f)] private float salvoInterval = 0.15f;

        [Header("Flare")]
        [Tooltip("Seconds a flare burns before it goes out and stops drawing missiles.")]
        [SerializeField, Min(0.1f)] private float burnTime = 3f;

        [Tooltip("Speed (m/s) a flare is thrown out at, down and to the side, on top of the plane's speed.")]
        [SerializeField, Min(0f)] private float ejectSpeed = 25f;

        [Tooltip("How quickly the air slows a flare down, per second. It falls behind the plane, away from it.")]
        [SerializeField, Min(0f)] private float drag = 1.5f;

        [Header("Look")]
        [Tooltip("Colour of the flare's light and trail.")]
        [SerializeField] private Color colour = new Color(1f, 0.02f, 0.01f);

        [Tooltip("Brightness of the flare's light.")]
        [SerializeField, Min(0f)] private float lightIntensity = 200f;

        [Tooltip("Material of the smoke trail (URP Particles Unlit works).")]
        [SerializeField] private Material trailMaterial;

        public int Count => count;
        public float ReloadTime => reloadTime;
        public int SalvoSize => salvoSize;
        public float SalvoInterval => salvoInterval;
        public float BurnTime => burnTime;
        public float EjectSpeed => ejectSpeed;
        public float Drag => drag;
        public Color Colour => colour;
        public float LightIntensity => lightIntensity;
        public Material TrailMaterial => trailMaterial;
    }
}
