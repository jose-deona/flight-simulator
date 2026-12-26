using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.Pool;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Machine gun of a plane. Fires while <see cref="PlaneInput.FireGun"/> is held, so the
    /// player and the AI pull the trigger the same way, at the rate and spread of a
    /// <see cref="WeaponStats"/> asset.
    ///
    /// Bullets come from an object pool: they are created the first time they are needed and
    /// then reused, instead of instantiating and destroying 15 objects a second.
    ///
    /// Each round heats the barrel and it cools over time; at full heat the gun stays blocked
    /// for a while, so it is fired in bursts. <see cref="Heat"/> and <see cref="IsOverheated"/>
    /// are there for the HUD and the AI.
    /// </summary>
    [RequireComponent(typeof(PlaneController), typeof(Rigidbody))]
    public class MachineGun : MonoBehaviour, IRespawnable
    {
        [SerializeField] private WeaponStats stats;

        [Tooltip("Where the rounds leave the plane, in the plane's local space (in front of the nose).")]
        [SerializeField] private Vector3 muzzleOffset = new Vector3(0f, 0f, 5f);

        [Tooltip("Bullets kept ready in the pool. With the default stats about 20 are in the air at once.")]
        [SerializeField, Min(1)] private int poolCapacity = 30;

        private PlaneController plane;
        private Rigidbody body;
        private ObjectPool<Bullet> pool;
        private Transform bulletParent;
        private float nextShotTime;
        private float overheatedUntil;

        public WeaponStats Stats => stats;

        /// <summary>From 0 (cold) to 1 (overheated). Rises with every round and falls over time.</summary>
        public float Heat { get; private set; }

        /// <summary>True while the gun is blocked after overheating. One <see cref="IsHarmless"/> only follows the real one, which does overheat.</summary>
        public bool IsOverheated => !IsHarmless && Time.time < overheatedUntil;

        /// <summary>
        /// True while rounds are coming out: the trigger is held and nothing stops the gun. A crashed
        /// plane cannot fire (PlaneCrash turns the flight model off), nor an overheated gun, nor any
        /// gun while time is stopped.
        /// </summary>
        public bool IsFiring => enabled && Time.timeScale > 0f && plane.enabled && plane.Input.FireGun && !IsOverheated;

        /// <summary>
        /// True when its rounds are only for show and do no damage: the gun of a plane flown on another
        /// computer, which is where its hits are decided.
        /// </summary>
        public bool IsHarmless { get; set; }

        /// <summary>Raised for every round fired, for the sound or a muzzle flash.</summary>
        public event System.Action<MachineGun> Fired;

        /// <summary>A respawned plane comes back with a cold gun.</summary>
        public void OnRespawn()
        {
            Heat = 0f;
            overheatedUntil = 0f;
            nextShotTime = 0f;
        }

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            body = GetComponent<Rigidbody>();

            if (stats == null)
            {
                Debug.LogError($"{name}: MachineGun has no WeaponStats assigned.", this);
                enabled = false;
                return;
            }

            // Bullets fly in world space, so they live under their own object instead of under the plane.
            bulletParent = new GameObject($"{name} Bullets").transform;
            pool = new ObjectPool<Bullet>(CreateBullet, OnTakeFromPool, OnReturnToPool, OnDestroyBullet,
                                          collectionCheck: true, defaultCapacity: poolCapacity, maxSize: poolCapacity * 4);
        }

        private void Update()
        {
            // The barrel cools all the time, also while blocked.
            Heat = Mathf.Max(0f, Heat - stats.CoolingPerSecond * Time.deltaTime);

            if (!IsFiring || Time.time < nextShotTime)
            {
                return;
            }

            nextShotTime = Time.time + 1f / stats.FireRate;
            Fire();

            Heat = Mathf.Min(1f, Heat + stats.HeatPerRound);
            if (Heat >= 1f)
            {
                overheatedUntil = Time.time + stats.OverheatLockout;
            }
        }

        private void Fire()
        {
            // A random direction inside the spread cone around the nose.
            Vector2 deviation = Random.insideUnitCircle * stats.Spread;
            Vector3 direction = transform.rotation * Quaternion.Euler(deviation.y, deviation.x, 0f) * Vector3.forward;

            // Rounds keep the plane's own velocity, like real ones, so they do not fall behind a fast plane.
            Vector3 velocity = body.linearVelocity + direction * stats.BulletSpeed;

            Bullet bullet = pool.Get();
            bullet.Launch(transform.TransformPoint(muzzleOffset), velocity, transform, ReturnBullet, IsHarmless);
            Fired?.Invoke(this);
        }

        private void ReturnBullet(Bullet bullet)
        {
            pool.Release(bullet);
        }

        private Bullet CreateBullet()
        {
            var go = new GameObject("Bullet", typeof(LineRenderer));
            go.transform.SetParent(bulletParent, false);
            var bullet = go.AddComponent<Bullet>();
            bullet.Init(stats);
            return bullet;
        }

        private static void OnTakeFromPool(Bullet bullet)
        {
            bullet.gameObject.SetActive(true);
        }

        private static void OnReturnToPool(Bullet bullet)
        {
            bullet.gameObject.SetActive(false);
        }

        private static void OnDestroyBullet(Bullet bullet)
        {
            // When the scene unloads, Unity may destroy the bullets before this gun clears its pool.
            if (bullet != null)
            {
                Destroy(bullet.gameObject);
            }
        }

        private void OnDestroy()
        {
            pool?.Clear();
            if (bulletParent != null)
            {
                Destroy(bulletParent.gameObject);
            }
        }
    }
}
