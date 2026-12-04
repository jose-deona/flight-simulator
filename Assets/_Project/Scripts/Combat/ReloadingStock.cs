using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// A limited stock of something a plane carries (missiles, flares) that refills one unit at a
    /// time while it is below its capacity. Plain C#, so every launcher counts and reloads the
    /// same way instead of each keeping its own timer.
    /// </summary>
    public class ReloadingStock
    {
        private readonly float reloadTime;
        private float reloadTimer;

        /// <param name="capacity">Units when full; the stock starts full.</param>
        /// <param name="reloadTime">Seconds to get one unit back.</param>
        public ReloadingStock(int capacity, float reloadTime)
        {
            Capacity = Mathf.Max(1, capacity);
            this.reloadTime = Mathf.Max(0.01f, reloadTime);
            Count = Capacity;
        }

        /// <summary>Units ready to use.</summary>
        public int Count { get; private set; }

        public int Capacity { get; }

        /// <summary>From 0 to 1: how far the next unit is from being reloaded (1 when full).</summary>
        public float ReloadProgress => Count >= Capacity ? 1f : reloadTimer / reloadTime;

        /// <summary>Back to a full stock with no reload under way, as when it was created.</summary>
        public void Refill()
        {
            Count = Capacity;
            reloadTimer = 0f;
        }

        /// <summary>Takes one unit if there is any left.</summary>
        public bool TryTake()
        {
            if (Count <= 0)
            {
                return false;
            }

            Count--;
            return true;
        }

        /// <summary>Advances the reload; call it every frame.</summary>
        public void Tick(float deltaTime)
        {
            if (Count >= Capacity)
            {
                reloadTimer = 0f;
                return;
            }

            reloadTimer += deltaTime;
            if (reloadTimer >= reloadTime)
            {
                reloadTimer -= reloadTime;
                Count++;
            }
        }
    }
}
