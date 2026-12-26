using System;
using FlightSimulator.Flight;
using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// Drops a salvo of flares on each press of DropFlares (Cross / X) from a limited stock that
    /// refills slowly. The flares are thrown down and to alternate sides, so they spread behind
    /// the plane where a chasing missile looks. Reads the plane's <see cref="PlaneInput"/>, so the
    /// player and the AI drop them the same way.
    /// </summary>
    [RequireComponent(typeof(PlaneController))]
    public class FlareDispenser : MonoBehaviour, IRespawnable
    {
        [SerializeField] private FlareSettings settings;

        [Tooltip("Where flares leave the plane, in the plane's axes (x right, y up, z forward).")]
        [SerializeField] private Vector3 dropOffset = new Vector3(0f, -1f, -3f);

        private PlaneController plane;
        private Rigidbody body;
        private ReloadingStock stock;
        private bool pressedLastFrame;
        private int flaresLeftInSalvo;
        private float nextFlareTime;
        private int side = 1;

        /// <summary>Raised every time a flare leaves the plane.</summary>
        public event Action<Flare> Dropped;

        /// <summary>Flares ready to drop.</summary>
        public int Count => stock != null ? stock.Count : 0;

        public int MaxCount => stock != null ? stock.Capacity : 0;

        /// <summary>From 0 to 1: how far the next flare is from being reloaded (1 when full).</summary>
        public float ReloadProgress => stock != null ? stock.ReloadProgress : 1f;

        private void Awake()
        {
            plane = GetComponent<PlaneController>();
            body = GetComponent<Rigidbody>();

            if (settings == null)
            {
                Debug.LogError($"{name}: FlareDispenser has no FlareSettings assigned.", this);
                enabled = false;
                return;
            }

            stock = new ReloadingStock(settings.Count, settings.ReloadTime);
        }

        private void Update()
        {
            stock.Tick(Time.deltaTime);

            // A salvo on the press, not while held, so holding Cross does not empty the stock at once.
            // None with time stopped, as in the countdown of an online game.
            bool pressed = plane.Input.DropFlares;
            if (pressed && !pressedLastFrame && Time.timeScale > 0f)
            {
                StartSalvo();
            }

            pressedLastFrame = pressed;
            DropSalvoFlares();
        }

        /// <summary>A respawned plane comes back with every flare and no salvo half dropped.</summary>
        public void OnRespawn()
        {
            stock?.Refill();
            flaresLeftInSalvo = 0;
            pressedLastFrame = false;
        }

        /// <summary>
        /// Starts a salvo if the plane is still flying and none is being dropped.
        /// Public so the AI or a test can drop flares without going through the input.
        /// </summary>
        public bool StartSalvo()
        {
            // A disabled PlaneController means the plane has crashed.
            if (!enabled || !plane.enabled || flaresLeftInSalvo > 0 || stock.Count <= 0)
            {
                return false;
            }

            flaresLeftInSalvo = settings.SalvoSize;
            nextFlareTime = Time.time;
            return true;
        }

        /// <summary>Drops the flares of the current salvo one by one, a short time apart.</summary>
        private void DropSalvoFlares()
        {
            while (flaresLeftInSalvo > 0 && Time.time >= nextFlareTime)
            {
                if (!plane.enabled || !stock.TryTake())
                {
                    flaresLeftInSalvo = 0;
                    return;
                }

                flaresLeftInSalvo--;
                nextFlareTime += settings.SalvoInterval;
                DropOne();
            }
        }

        private void DropOne()
        {
            // Down and to one side, alternating, on top of the plane's own velocity.
            Vector3 throwDirection = (-transform.up + transform.right * side * 0.6f).normalized;
            side = -side;

            Vector3 planeVelocity = body != null ? body.linearVelocity : Vector3.zero;
            Vector3 position = transform.TransformPoint(dropOffset);
            Drop(position, planeVelocity + throwDirection * settings.EjectSpeed);
        }

        /// <summary>
        /// Puts a burning flare in the air. Public to repeat one that this plane dropped on another
        /// computer, from where it left there. It takes none from the stock.
        /// </summary>
        public void Drop(Vector3 position, Vector3 velocity)
        {
            Dropped?.Invoke(Flare.Drop(settings, position, velocity));
        }
    }
}
