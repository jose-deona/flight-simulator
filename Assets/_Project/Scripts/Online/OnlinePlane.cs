using System;
using System.Collections.Generic;
using FlightSimulator.Combat;
using FlightSimulator.Flight;
using FlightSimulator.Settings;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// One pilot of an online game, a player or an AI. There is one per pilot on every computer. On the
    /// pilot's own, it sends the state of the plane they are flying many times a second: the normal one of
    /// the scene for the player, and the ones of <see cref="OnlineBots"/> for the AIs, which all fly on the
    /// host's computer. On the others, it creates a <see cref="RemotePlane"/> and moves it with what arrives.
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

        [Tooltip("On for the planes flown by the AI on the host's computer (OnlineBot prefab).")]
        [SerializeField] private bool isBot;

        /// <summary>What the AIs are called, by number. With the AI in front, none is longer than a nickname.</summary>
        private static readonly string[] BotNames =
        {
            "VIPER", "COBRA", "FALCON", "RAVEN", "HAWK", "PHANTOM", "MANTIS", "SHARK", "WOLF", "DRAGON", "LYNX", "EAGLE",
        };

        private static readonly List<OnlinePlane> all = new List<OnlinePlane>();

        /// <summary>1 for the host, 2 for the next one... 0 until it is known. Handed out by the host.</summary>
        private readonly NetworkVariable<byte> number = new NetworkVariable<byte>();

        /// <summary>The team the pilot is on in a team battle. Kept by the host.</summary>
        private readonly NetworkVariable<byte> team = new NetworkVariable<byte>();

        /// <summary>The name the player picked, sent by them.</summary>
        private readonly NetworkVariable<FixedString32Bytes> nickname = new NetworkVariable<FixedString32Bytes>(writePerm: NetworkVariableWritePermission.Owner);

        /// <summary>True once the player's city is built. Kept by the host.</summary>
        private readonly NetworkVariable<bool> inCity = new NetworkVariable<bool>();

        private byte startingTeam;
        private FixedString32Bytes cleanedFrom;
        private string cleanName = "";
        private PlaneSampler sampler;
        private PlaneRespawn respawn;
        private PlaneCrash crash;
        private float sinceSent;

        /// <summary>Every pilot in the game, this player and the AIs too.</summary>
        public static IReadOnlyList<OnlinePlane> All => all;

        /// <summary>How many of them are people.</summary>
        public static int PlayerCount { get; private set; }

        /// <summary>The player at this computer, or null while there is none.</summary>
        public static OnlinePlane Local { get; private set; }

        /// <summary>True when every player has their city built.</summary>
        public static bool AreAllInCity => all.TrueForAll(pilot => pilot.isBot || pilot.inCity.Value);

        /// <summary>Raised when a pilot comes into the game, and when one leaves.</summary>
        public static event Action<OnlinePlane> Joined;

        public static event Action<OnlinePlane> Left;

        /// <summary>Raised when the pilot has a plane on this computer: <see cref="Plane"/>.</summary>
        public event Action<OnlinePlane> GotPlane;

        /// <summary>The pilot's number, from 1. Nobody else in the game has it.</summary>
        public int Number => number.Value;

        /// <summary>
        /// The team the pilot is on in a team battle: <see cref="OnlineRules.FirstSide"/> or
        /// <see cref="OnlineRules.SecondSide"/>. It is there in every mode, but only that one looks at it.
        /// </summary>
        public int TeamNumber => team.Value;

        /// <summary>True when the AI flies it, on the host's computer.</summary>
        public bool IsBot => isBot;

        /// <summary>What to call the pilot: their nickname or, when they have none, their number.</summary>
        public string Name
        {
            get
            {
                if (isBot)
                {
                    return $"AI {BotNames[Number % BotNames.Length]}";
                }

                if (!nickname.Value.Equals(cleanedFrom))
                {
                    cleanedFrom = nickname.Value;
                    cleanName = Nickname.Clean(cleanedFrom.ToString());
                }

                return cleanName.Length > 0 ? cleanName : $"PLAYER {Number}";
            }
        }

        /// <summary>True for the player whose computer runs the game.</summary>
        public bool IsHostPlayer => !isBot && OwnerClientId == NetworkManager.ServerClientId;

        /// <summary>The plane on this computer when it is flown on another one. Null when it is flown here and until it is first heard from.</summary>
        public RemotePlane Remote { get; private set; }

        /// <summary>The pilot's plane on this computer: the real one when it is flown here, and <see cref="Remote"/> when it is not. Null while there is none.</summary>
        public GameObject Plane { get; private set; }

        /// <summary>True while the pilot has a plane on this computer and it has not crashed.</summary>
        public bool IsFlying => Plane != null && !crash.HasCrashed;

        /// <summary>Which life the pilot is on. See <see cref="PlaneState.Life"/>.</summary>
        public byte Life => Remote != null ? Remote.Life : sampler != null ? sampler.Life : (byte)0;

        /// <summary>The pilot with that number, or null.</summary>
        public static OnlinePlane Find(int number)
        {
            return all.Find(pilot => pilot.Number == number);
        }

        /// <summary>The pilot who flies that plane, or null when nobody does.</summary>
        public static OnlinePlane Find(GameObject plane)
        {
            return plane != null ? all.Find(pilot => pilot.Plane == plane) : null;
        }

        public override void OnNetworkSpawn()
        {
            // The players are in the game before the city loads.
            DontDestroyOnLoad(gameObject);

            if (IsServer)
            {
                number.Value = FreeNumber();
                team.Value = startingTeam != 0 ? startingTeam : OnlineRules.SmallerTeam();
            }

            all.Add(this);
            if (!isBot)
            {
                PlayerCount++;
            }

            if (IsOwner && !isBot)
            {
                Local = this;
                nickname.Value = OnlineSession.Current != null ? OnlineSession.Current.PlayerName : "";
            }

            Joined?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            all.Remove(this);
            if (!isBot)
            {
                PlayerCount--;
            }

            if (Local == this)
            {
                Local = null;
            }

            ReleasePlane();
            if (Remote != null)
            {
                Destroy(Remote.gameObject);
            }
            else if (isBot && Plane != null)
            {
                Destroy(Plane);
            }

            Left?.Invoke(this);
        }

        /// <summary>Picks the team the pilot comes in with, instead of the smaller one. Only for the host, and before it is spawned.</summary>
        public void StartOnTeam(byte side)
        {
            startingTeam = side;
        }

        /// <summary>Goes over to the other team. Only this player can, and only before the game starts.</summary>
        public void SwitchTeam()
        {
            SwitchTeamRpc();
        }

        // The game may have started while this was on its way.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SwitchTeamRpc()
        {
            if (OnlineMatch.Current != null && !OnlineMatch.Current.HasStarted)
            {
                team.Value = OnlineRules.OtherTeam(team.Value);
            }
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
                if (isBot)
                {
                    // OnlineBots has not given it a plane yet.
                    return;
                }

                Fly(OnlineArena.Current.Player);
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
                Remote.name = Name;
                Remote.TakeOver();
                Remote.Receive(state);
                GetPlane(Remote.gameObject);
                return;
            }

            Remote.Receive(state);
        }

        /// <summary>Gives the pilot a plane that is flown on this computer, to be sent to the others.</summary>
        public void Fly(PlaneController plane)
        {
            sampler = new PlaneSampler(plane);
            respawn = plane.GetComponent<PlaneRespawn>();
            respawn.Respawned += OnRespawned;
            GetPlane(plane.gameObject);
        }

        private void GetPlane(GameObject plane)
        {
            Plane = plane;
            crash = plane.GetComponent<PlaneCrash>();
            if (OnlineRules.Current != null)
            {
                Team side = plane.TryGetComponent(out Team own) ? own : plane.AddComponent<Team>();
                side.Number = OnlineRules.Current.SideOf(this);
            }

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
            while (all.Exists(pilot => pilot.Number == free))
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
            PlayerCount = 0;
            Local = null;
            Joined = null;
            Left = null;
        }
    }
}
