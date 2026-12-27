using System.Collections.Generic;
using FlightSimulator.Game;
using Unity.Netcode;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// The rules of an online game: who is on whose side, how many lives each pilot has and when it is over.
    /// The host chooses the <see cref="OnlineMode"/> before starting and decides the result, so it is the same
    /// for everyone. It is over when only one side is left, or when no player is.
    ///
    /// The lives are not sent: they are the ones the pilot started with less the times they have gone down,
    /// which <see cref="OnlineDamage"/> already counts.
    /// </summary>
    public class OnlineRules : NetworkBehaviour
    {
        /// <summary>Value of the winner while the game goes on. No side has it.</summary>
        private const byte Undecided = 0;

        /// <summary>Value of the winner when the last players went down and nobody else had won.</summary>
        private const byte Nobody = byte.MaxValue;

        /// <summary>The two sides when there are teams.</summary>
        public const byte FirstSide = 1;
        public const byte SecondSide = 2;

        [Tooltip("Lives of each player, counting the plane they start with.")]
        [SerializeField, Min(1)] private int playerLives = 3;

        [Tooltip("Lives of each AI pilot.")]
        [SerializeField, Min(1)] private int botLives = 2;

        private readonly NetworkVariable<OnlineMode> mode = new NetworkVariable<OnlineMode>();
        private readonly NetworkVariable<byte> winner = new NetworkVariable<byte>();
        private readonly HashSet<int> sidesLeft = new HashSet<int>();

        /// <summary>The rules of the game this player is in, or null before they arrive.</summary>
        public static OnlineRules Current { get; private set; }

        public OnlineMode Mode => mode.Value;

        public int PlayerLives => playerLives;

        /// <summary>True when there are allies.</summary>
        public bool HasTeams => Mode != OnlineMode.FreeForAll;

        /// <summary>True once the host has decided the result.</summary>
        public bool IsOver => winner.Value != Undecided;

        public override void OnNetworkSpawn()
        {
            Current = this;
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>Goes to the next mode (+1) or the one before (-1), round and round. Only the host can, and only before starting.</summary>
        public void ChangeMode(int step)
        {
            if (IsServer && OnlineMatch.Current != null && !OnlineMatch.Current.HasStarted)
            {
                const int modes = (int)OnlineMode.Teams + 1;
                mode.Value = (OnlineMode)(((int)mode.Value + step + modes) % modes);
            }
        }

        public static byte OtherTeam(byte team)
        {
            return team == FirstSide ? SecondSide : FirstSide;
        }

        /// <summary>
        /// The team for someone who has just arrived: the one with fewer pilots still in the game or, when they
        /// are even, the one with fewer players, whose place an AI is keeping.
        /// </summary>
        public static byte SmallerTeam()
        {
            int pilots = 0;
            int players = 0;
            foreach (OnlinePlane pilot in OnlinePlane.All)
            {
                if (Current == null || !Current.IsOut(pilot))
                {
                    int side = pilot.TeamNumber == FirstSide ? 1 : -1;
                    pilots += side;
                    players += pilot.IsBot ? 0 : side;
                }
            }

            return (pilots != 0 ? pilots : players) > 0 ? SecondSide : FirstSide;
        }

        /// <summary>The side a pilot fights on. In a team battle, the team they chose in the lobby.</summary>
        public int SideOf(OnlinePlane pilot)
        {
            return Mode switch
            {
                OnlineMode.PlayersAgainstAI => pilot.IsBot ? SecondSide : FirstSide,
                OnlineMode.Teams => pilot.TeamNumber,
                _ => pilot.Number,
            };
        }

        /// <summary>Lives a pilot has left, counting the plane they are flying.</summary>
        public int LivesOf(OnlinePlane pilot)
        {
            return Mathf.Max(0, (pilot.IsBot ? botLives : playerLives) - pilot.GetComponent<OnlineDamage>().Losses);
        }

        /// <summary>True when the pilot has gone down for good.</summary>
        public bool IsOut(OnlinePlane pilot)
        {
            return LivesOf(pilot) == 0;
        }

        private void Update()
        {
            if (!IsSpawned || OnlineArena.Current == null)
            {
                return;
            }

            if (IsServer && !IsOver && OnlineMatch.Current != null && OnlineMatch.Current.TimeToStart <= 0d)
            {
                Judge();
            }

            if (IsOver && OnlinePlane.Local != null)
            {
                // Only the first time does anything.
                bool won = winner.Value == SideOf(OnlinePlane.Local);
                OnlineArena.Current.End(won ? MatchResult.Victory : MatchResult.GameOver, ResultText(won));
            }
        }

        private void Judge()
        {
            bool playersLeft = false;
            sidesLeft.Clear();
            foreach (OnlinePlane pilot in OnlinePlane.All)
            {
                if (!IsOut(pilot))
                {
                    sidesLeft.Add(SideOf(pilot));
                    playersLeft |= !pilot.IsBot;
                }
            }

            if (sidesLeft.Count == 1)
            {
                foreach (int side in sidesLeft)
                {
                    winner.Value = (byte)side;
                }
            }
            else if (!playersLeft)
            {
                // The AIs could go on for minutes with nobody to see it.
                winner.Value = Nobody;
            }
        }

        private string ResultText(bool won)
        {
            if (winner.Value == Nobody)
            {
                return "No players left";
            }

            switch (Mode)
            {
                case OnlineMode.PlayersAgainstAI:
                    return won ? "The players win" : "The AI wins";
                case OnlineMode.Teams:
                    return won ? "Your team wins" : "The other team wins";
                default:
                    OnlinePlane last = OnlinePlane.Find(winner.Value);
                    return won ? "You are the last one flying" : last != null ? $"{last.Name} wins" : "Someone else wins";
            }
        }
    }
}
