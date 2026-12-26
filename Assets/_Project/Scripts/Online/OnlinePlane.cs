using System;
using System.Collections.Generic;
using FlightSimulator.Flight;
using FlightSimulator.Settings;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// One player of an online game. There is one per player on every computer. On the player's own, it
    /// sends the state of the plane they are flying, which is the normal one of the scene, many times a
    /// second. On the others, it creates a <see cref="RemotePlane"/> and moves it with what arrives.
    ///
    /// What the planes do to each other is up to <see cref="OnlineDamage"/> and <see cref="OnlineWeapons"/>,
    /// which are on the same object.
    ///
    /// Each player simulates their own plane, so the controls answer at once however far the host is.
    /// The states are sent without guarantees: a lost one is not worth waiting for, the next one is newer.
    /// </summary>
    public class OnlinePlane : NetworkBehaviour
    {
        [Tooltip("Plane drawn for the other players (RemotePlane prefab).")]
        [SerializeField] private RemotePlane remotePlanePrefab;

        [Tooltip("Times a second the plane is sent to the others.")]
        [SerializeField, Range(5f, 50f)] private float sendsPerSecond = 25f;

        private static readonly List<OnlinePlane> all = new List<OnlinePlane>();

        /// <summary>1 for the host, 2 for the next one... 0 until it is known. Handed out by the host.</summary>
        private readonly NetworkVariable<byte> number = new NetworkVariable<byte>();

        /// <summary>The name the player picked, sent by them.</summary>
        private readonly NetworkVariable<FixedString32Bytes> nickname = new NetworkVariable<FixedString32Bytes>(writePerm: NetworkVariableWritePermission.Owner);

        /// <summary>True once the player's city is built. Kept by the host.</summary>
        private readonly NetworkVariable<bool> inCity = new NetworkVariable<bool>();

        private FixedString32Bytes cleanedFrom;
        private string cleanName = "";
        private PlaneSampler sampler;
        private PlaneRespawn respawn;
        private float sinceSent;

        /// <summary>Every player in the game, this one too.</summary>
        public static IReadOnlyList<OnlinePlane> All => all;

        /// <summary>The player at this computer, or null while there is none.</summary>
        public static OnlinePlane Local { get; private set; }

        /// <summary>True when every player has their city built.</summary>
        public static bool AreAllInCity => all.TrueForAll(player => player.inCity.Value);

        /// <summary>Raised when a player comes into the game, and when one leaves.</summary>
        public static event Action<OnlinePlane> Joined;

        public static event Action<OnlinePlane> Left;

        /// <summary>Raised when the player has a plane on this computer: <see cref="Plane"/>.</summary>
        public event Action<OnlinePlane> GotPlane;

        /// <summary>The player's number, from 1. Nobody else in the game has it.</summary>
        public int Number => number.Value;

        /// <summary>What to call the player: their nickname or, when they have none, their number.</summary>
        public string Name
        {
            get
            {
                if (!nickname.Value.Equals(cleanedFrom))
                {
                    cleanedFrom = nickname.Value;
                    cleanName = Nickname.Clean(cleanedFrom.ToString());
                }

                return cleanName.Length > 0 ? cleanName : $"PLAYER {Number}";
            }
        }

        /// <summary>True for the player whose computer runs the game.</summary>
        public bool IsHostPlayer => OwnerClientId == NetworkManager.ServerClientId;

        /// <summary>The other player's plane on this computer. Null for the local player and until it is first heard from.</summary>
        public RemotePlane Remote { get; private set; }

        /// <summary>The player's plane on this computer: the one of the scene for the local player, and <see cref="Remote"/> for the others. Null while there is none.</summary>
        public GameObject Plane { get; private set; }

        /// <summary>Which life the player is on. See <see cref="PlaneState.Life"/>.</summary>
        public byte Life => Remote != null ? Remote.Life : sampler != null ? sampler.Life : (byte)0;

        /// <summary>The player with that number, or null.</summary>
        public static OnlinePlane Find(int number)
        {
            return all.Find(player => player.Number == number);
        }

        /// <summary>The player at that computer of the network, or null.</summary>
        public static OnlinePlane FindByClient(ulong clientId)
        {
            return all.Find(player => player.OwnerClientId == clientId);
        }

        /// <summary>The player who flies that plane, or null when nobody does.</summary>
        public static OnlinePlane Find(GameObject plane)
        {
            return plane != null ? all.Find(player => player.Plane == plane) : null;
        }

        public override void OnNetworkSpawn()
        {
            // The players are in the game before the city loads.
            DontDestroyOnLoad(gameObject);

            if (IsServer)
            {
                number.Value = FreeNumber();
            }

            all.Add(this);
            if (IsOwner)
            {
                Local = this;
                nickname.Value = OnlineSession.Current != null ? OnlineSession.Current.PlayerName : "";
            }

            Joined?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            all.Remove(this);
            if (Local == this)
            {
                Local = null;
            }

            ReleasePlane();
            if (Remote != null)
            {
                Destroy(Remote.gameObject);
            }

            Left?.Invoke(this);
        }

        /// <summary>Tells the host that the city is built on this computer.</summary>
        public void EnterCity()
        {
            InCityRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void InCityRpc()
        {
            inCity.Value = true;
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsOwner || OnlineArena.Current == null)
            {
                return;
            }

            if (respawn == null)
            {
                TakePlane(OnlineArena.Current.Player);
            }

            sampler.Step(Time.fixedDeltaTime);
            sinceSent += Time.fixedDeltaTime;
            if (sinceSent * sendsPerSecond >= 0.999f)
            {
                sinceSent = 0f;
                if (all.Count > 1)
                {
                    StateRpc(sampler.Read());
                }
            }
        }

        [Rpc(SendTo.NotMe, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
        private void StateRpc(PlaneState state)
        {
            if (OnlineArena.Current == null)
            {
                // Still loading the city.
                return;
            }

            if (Remote == null)
            {
                if (state.Crashed)
                {
                    // Nobody here saw it fly: it appears when it respawns.
                    return;
                }

                Remote = Instantiate(remotePlanePrefab, state.Position, state.Rotation);
                Remote.name = $"Player {Number}";
                Remote.TakeOver();
                Remote.Receive(state);
                GetPlane(Remote.gameObject);
                return;
            }

            Remote.Receive(state);
        }

        private void TakePlane(PlaneController plane)
        {
            sampler = new PlaneSampler(plane);
            respawn = plane.GetComponent<PlaneRespawn>();
            respawn.Respawned += OnRespawned;
            GetPlane(plane.gameObject);
        }

        private void GetPlane(GameObject plane)
        {
            Plane = plane;
            GotPlane?.Invoke(this);
        }

        private void ReleasePlane()
        {
            if (respawn != null)
            {
                respawn.Respawned -= OnRespawned;
                respawn = null;
            }
        }

        private void OnRespawned(PlaneRespawn respawned)
        {
            sampler.OnRespawned();
        }

        /// <summary>The lowest number nobody has, so whoever comes back after leaving fills the gap.</summary>
        private static byte FreeNumber()
        {
            byte free = 1;
            while (all.Exists(player => player.Number == free))
            {
                free++;
            }

            return free;
        }

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            all.Clear();
            Local = null;
            Joined = null;
            Left = null;
        }
    }
}
