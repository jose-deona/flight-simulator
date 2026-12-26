using System;
using FlightSimulator.Combat;
using FlightSimulator.Flight;
using Unity.Netcode;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// The damage the pilots do to each other, and who shot down whom. Whoever fires decides whether they
    /// hit, on what they see, because aiming at a plane that is not where it is drawn would be hopeless.
    /// The hit is sent to the computer where the plane is flown, and only that one takes the health away and
    /// says when the plane goes down, so all the others see the same. Between two planes flown on the same
    /// computer, as the host's and the AIs', nothing has to be sent.
    /// </summary>
    [RequireComponent(typeof(OnlinePlane))]
    public class OnlineDamage : NetworkBehaviour
    {
        /// <summary>
        /// Seconds after a hit during which going down is the work of whoever hit, although what finishes the
        /// plane off is a building: it is usually the hit that sends it there.
        /// </summary>
        private const float BlameTime = 5f;

        /// <summary>Counted by the host.</summary>
        private readonly NetworkVariable<ushort> kills = new NetworkVariable<ushort>();
        private readonly NetworkVariable<ushort> losses = new NetworkVariable<ushort>();

        private OnlinePlane player;
        private Health health;
        private PlaneCrash crash;
        private OnlinePlane lastShooter;
        private float lastHitTime;

        /// <summary>Raised on every computer when a pilot goes down, with who shot them down, or null when nobody did.</summary>
        public static event Action<OnlinePlane, OnlinePlane> WentDown;

        /// <summary>Pilots this one has shot down.</summary>
        public int Kills => kills.Value;

        /// <summary>Times this pilot has gone down, shot or not.</summary>
        public int Losses => losses.Value;

        private void Awake()
        {
            player = GetComponent<OnlinePlane>();
        }

        public override void OnNetworkSpawn()
        {
            player.GotPlane += OnGotPlane;
        }

        public override void OnNetworkDespawn()
        {
            player.GotPlane -= OnGotPlane;
            if (crash != null)
            {
                crash.Crashed -= OnCrashed;
                health.Damaged -= OnDamaged;
            }
        }

        private void OnGotPlane(OnlinePlane owner)
        {
            health = owner.Plane.GetComponent<Health>();
            if (IsOwner)
            {
                crash = owner.Plane.GetComponent<PlaneCrash>();
                crash.Crashed += OnCrashed;
                health.Damaged += OnDamaged;
            }
            else
            {
                health.KeptElsewhere = SendHit;
            }
        }

        /// <summary>A plane flown on another computer has been hit on this one.</summary>
        private void SendHit(float amount, Vector3 point, GameObject source)
        {
            // Every computer answers only for the shots of the planes flown on it.
            OnlinePlane shooter = OnlinePlane.Find(source);
            if (IsSpawned && shooter != null && shooter.IsOwner)
            {
                HitRpc(amount, player.Life, (byte)shooter.Number);
            }
        }

        /// <param name="life">The life the shooter saw, so a late hit does not hurt a plane that has just respawned.</param>
        /// <param name="shooterNumber">Number of the pilot who hit it, who has to be flown on the computer that sends this.</param>
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
        private void HitRpc(float amount, byte life, byte shooterNumber, RpcParams rpcParams = default)
        {
            OnlinePlane shooter = OnlinePlane.Find(shooterNumber);
            if (health == null || shooter == null || shooter == player || life != player.Life
                || shooter.OwnerClientId != rpcParams.Receive.SenderClientId)
            {
                return;
            }

            health.TakeDamage(amount, health.transform.position, shooter.Plane);
        }

        /// <summary>
        /// A plane flown here has lost health, whether the hit came from another computer or not. A hit on the
        /// wreck does not count, or its shooter could be credited with the next life too.
        /// </summary>
        private void OnDamaged(Health damaged, float amount)
        {
            OnlinePlane shooter = OnlinePlane.Find(damaged.LastDamageSource);
            if (shooter != null && shooter != player && !crash.HasCrashed)
            {
                lastShooter = shooter;
                lastHitTime = Time.time;
            }
        }

        private void OnCrashed(PlaneCrash crashed)
        {
            bool shotDown = lastShooter != null && Time.time - lastHitTime <= BlameTime;
            DownRpc((byte)(shotDown ? lastShooter.Number : 0));
            lastShooter = null;
        }

        /// <param name="shooterNumber">Number of the pilot who did it, or 0 when nobody did.</param>
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        private void DownRpc(byte shooterNumber)
        {
            OnlinePlane shooter = shooterNumber > 0 ? OnlinePlane.Find(shooterNumber) : null;
            if (IsServer)
            {
                losses.Value++;
                if (shooter != null)
                {
                    shooter.GetComponent<OnlineDamage>().kills.Value++;
                }
            }

            WentDown?.Invoke(player, shooter);
        }

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            WentDown = null;
        }
    }
}
