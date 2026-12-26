using System;
using FlightSimulator.Combat;
using FlightSimulator.Flight;
using Unity.Netcode;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// The damage the players do to each other, and who shot down whom. Whoever fires decides whether they
    /// hit, on what they see, because aiming at a plane that is not where it is drawn would be hopeless.
    /// The hit is sent to whoever flies the plane, and only that computer takes the health away and says when
    /// the plane goes down, so all the others see the same.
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

        /// <summary>Raised on every computer when a player goes down, with who shot them down, or null when nobody did.</summary>
        public static event Action<OnlinePlane, OnlinePlane> WentDown;

        /// <summary>Players this one has shot down.</summary>
        public int Kills => kills.Value;

        /// <summary>Times this player has gone down, shot or not.</summary>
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
            }
        }

        private void OnGotPlane(OnlinePlane owner)
        {
            health = owner.Plane.GetComponent<Health>();
            if (IsOwner)
            {
                crash = owner.Plane.GetComponent<PlaneCrash>();
                crash.Crashed += OnCrashed;
            }
            else
            {
                health.KeptElsewhere = SendHit;
            }
        }

        /// <summary>Another player's plane has been hit on this computer.</summary>
        private void SendHit(float amount, Vector3 point, GameObject source)
        {
            // Everyone answers for their own shots only.
            if (IsSpawned && OnlinePlane.Local != null && source == OnlinePlane.Local.Plane)
            {
                HitRpc(amount, player.Life);
            }
        }

        /// <param name="life">The life the shooter saw, so a late hit does not hurt a plane that has just respawned.</param>
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
        private void HitRpc(float amount, byte life, RpcParams rpcParams = default)
        {
            OnlinePlane shooter = OnlinePlane.FindByClient(rpcParams.Receive.SenderClientId);
            if (health == null || shooter == null || shooter == player || life != player.Life || health.IsInvulnerable)
            {
                return;
            }

            lastShooter = shooter;
            lastHitTime = Time.time;
            health.TakeDamage(amount, health.transform.position, shooter.Plane);
        }

        private void OnCrashed(PlaneCrash crashed)
        {
            bool shotDown = lastShooter != null && Time.time - lastHitTime <= BlameTime;
            DownRpc((byte)(shotDown ? lastShooter.Number : 0));
            lastShooter = null;
        }

        /// <param name="shooterNumber">Number of the player who did it, or 0 when nobody did.</param>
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
