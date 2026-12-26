using System;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Fires missiles when the pilot presses FireMissile (Circle / F), from a limited stock
    /// that refills one missile at a time. Each missile chases the target given by an
    /// <see cref="ITargetProvider"/> (the target lock from #35), or flies straight when there
    /// is none. Reads the plane's <see cref="PlaneInput"/>, so the player and the AI fire it
    /// the same way.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class MissileLauncher : MonoBehaviour, IRespawnable
    {
        [SerializeField] private MissileStats stats;

        [Tooltip("Component that says what to aim at (implements ITargetProvider). " +
                 "Empty: one on this plane is used if there is any, otherwise missiles fly straight.")]
        [SerializeField] private MonoBehaviour targetSource;

        [Tooltip("Where missiles leave the plane, in the plane's axes (x right, y up, z forward).")]
        [SerializeField] private Vector3 launchOffset = new Vector3(0f, -1.5f, 5f);

        private PlaneController plane;
        private ITargetProvider targets;
        private bool firePressedLastFrame;
        private ReloadingStock stock;

        /// <summary>Raised every time a missile is fired.</summary>
        public event Action<Missile> Fired;

        /// <summary>Missiles ready to fire.</summary>
        public int Ammo => stock != null ? stock.Count : 0;

        public int MaxAmmo => stock != null ? stock.Capacity : 0;

        /// <summary>From 0 to 1: how far the next missile is from being reloaded (1 when full).</summary>
        public float ReloadProgress => stock != null ? stock.ReloadProgress : 1f;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();

            if (stats == null)
            {
                Debug.LogError($"{name}: MissileLauncher has no MissileStats assigned.", this);
                enabled = false;
                return;
            }

            targets = targetSource as ITargetProvider;
            if (targetSource != null && targets == null)
            {
                Debug.LogWarning($"{name}: {targetSource.GetType().Name} does not implement ITargetProvider; missiles will fly straight.", this);
            }

            if (targets == null)
            {
                targets = GetComponent<ITargetProvider>();
            }

            stock = new ReloadingStock(stats.Count, stats.ReloadTime);
        }

        private void Update()
        {
            stock.Tick(Time.deltaTime);

            // Fire on the press, not while held, so holding Circle does not empty the stock at once.
            // With time stopped, as in the countdown of an online game, the missile would hang in the air.
            bool firePressed = plane.Input.FireMissile;
            if (firePressed && !firePressedLastFrame && Time.timeScale > 0f)
            {
                TryFire();
            }

            firePressedLastFrame = firePressed;
        }

        /// <summary>A respawned plane comes back with every missile.</summary>
        public void OnRespawn()
        {
            stock?.Refill();
            firePressedLastFrame = false;
        }

        /// <summary>
        /// Fires one missile if there is any left and the plane is still flying.
        /// Public so the AI or a test can fire without going through the input.
        /// </summary>
        public bool TryFire()
        {
            // A disabled PlaneController means the plane has crashed.
            if (!enabled || !plane.enabled || !stock.TryTake())
            {
                return false;
            }

            Transform target = targets != null ? targets.CurrentTarget : null;
            Vector3 position = transform.TransformPoint(launchOffset);
            Missile missile = Missile.Launch(stats, position, transform.rotation, target, transform);
            Fired?.Invoke(missile);
            return true;
        }

        /// <summary>
        /// Fires a harmless copy of a missile that this plane fired on another computer, <paramref name="age"/>
        /// seconds ago, from where it left there. It takes none from the stock.
        /// </summary>
        public Missile FireCopy(Vector3 position, Quaternion rotation, Transform target, float age)
        {
            Missile missile = Missile.LaunchCopy(stats, position, rotation, target, transform, age);
            Fired?.Invoke(missile);
            return missile;
        }
    }
}
