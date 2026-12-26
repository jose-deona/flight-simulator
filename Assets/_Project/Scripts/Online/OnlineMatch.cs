using FlightSimulator.Settings;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlightSimulator.Online
{
    /// <summary>
    /// What all the players of an online game share, decided by the host. First they wait together in the
    /// menu until the host starts the game. Then each computer builds the same city, clouds and time of
    /// day from the seed the host picked, so not a single building has to be sent, and waits there, with
    /// time stopped, for the slowest one. When everyone is in, the host sets the moment it starts and all
    /// of them count down to it. Whoever joins later goes straight in.
    /// </summary>
    public class OnlineMatch : NetworkBehaviour
    {
        /// <summary>Players needed to start: alone there is the normal game.</summary>
        public const int FewestPlayers = 2;

        [Tooltip("Scene the game is played in. It has to be in the Build Settings.")]
        [SerializeField] private string gameScene = "CityScene";

        [Tooltip("Seconds of the countdown, once everyone is in the city.")]
        [SerializeField, Range(1, 10)] private int countdown = 3;

        [Tooltip("Seconds the players who are already in the city wait for the others before starting without them.")]
        [SerializeField, Min(0f)] private float longestWait = 20f;

        /// <summary>Seed of the world, 0 while the host has not started the game.</summary>
        private readonly NetworkVariable<int> worldSeed = new NetworkVariable<int>();

        /// <summary>Shared time at which the planes start flying, 0 while it is not known.</summary>
        private readonly NetworkVariable<double> startsAt = new NetworkVariable<double>();

        private bool opened;
        private double giveUpAt;

        /// <summary>The match this player is in, or null before it arrives.</summary>
        public static OnlineMatch Current { get; private set; }

        /// <summary>True once the host has started the game, although its countdown may not be over.</summary>
        public bool HasStarted => worldSeed.Value != 0;

        /// <summary>True when the host can start the game: nobody is left alone in it.</summary>
        public bool CanStart => IsServer && !HasStarted && OnlinePlane.PlayerCount >= FewestPlayers;

        /// <summary>Seconds until the planes start flying, negative after that, or null while someone is still loading the city.</summary>
        public double? TimeToStart => startsAt.Value > 0d ? startsAt.Value - OnlineClock.Now : null;

        /// <summary>Seconds the countdown starts from.</summary>
        public int Countdown => countdown;

        public override void OnNetworkSpawn()
        {
            Current = this;
            DontDestroyOnLoad(gameObject);
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>Takes everyone to the city. Only the host can, and only when <see cref="CanStart"/>.</summary>
        public void StartGame()
        {
            if (CanStart)
            {
                worldSeed.Value = Random.Range(1, int.MaxValue);
            }
        }

        private void Update()
        {
            if (!IsSpawned || !HasStarted)
            {
                return;
            }

            // The place each player starts from needs their number.
            if (!opened && OnlinePlane.Local != null && OnlinePlane.Local.Number > 0)
            {
                opened = true;
                MatchWorld.Seed = worldSeed.Value;
                SceneManager.LoadScene(gameScene);
            }

            if (IsServer && startsAt.Value == 0d && OnlineArena.Current != null)
            {
                SetStart();
            }
        }

        // Half a second more than the countdown, so the news arrive before it and everyone sees all of it.
        private void SetStart()
        {
            if (giveUpAt == 0d)
            {
                giveUpAt = OnlineClock.Now + longestWait;
            }

            if (OnlinePlane.AreAllInCity || OnlineClock.Now > giveUpAt)
            {
                startsAt.Value = OnlineClock.Now + countdown + 0.5d;
            }
        }
    }
}
