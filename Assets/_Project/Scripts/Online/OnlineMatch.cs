using FlightSimulator.Settings;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlightSimulator.Online
{
    /// <summary>
    /// What all the players of an online game share. For now it is the seed of the world: the host picks
    /// it, and each computer builds the same city, clouds and time of day from it, so not a single
    /// building has to be sent. Whoever joins late gets it too, and loads the city when it arrives.
    /// </summary>
    public class OnlineMatch : NetworkBehaviour
    {
        [Tooltip("Scene the game is played in. It has to be in the Build Settings.")]
        [SerializeField] private string gameScene = "CityScene";

        private readonly NetworkVariable<int> worldSeed = new NetworkVariable<int>();
        private bool opened;

        /// <summary>The match being played, or null before it arrives.</summary>
        public static OnlineMatch Current { get; private set; }

        public override void OnNetworkSpawn()
        {
            Current = this;
            DontDestroyOnLoad(gameObject);
            if (IsServer)
            {
                worldSeed.Value = Random.Range(1, int.MaxValue);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        private void Update()
        {
            // The city needs the seed, and the place each player starts from needs their number.
            bool ready = IsSpawned && worldSeed.Value != 0 && OnlinePlane.Local != null && OnlinePlane.Local.Number > 0;
            if (!ready || opened)
            {
                return;
            }

            opened = true;
            MatchWorld.Seed = worldSeed.Value;
            SceneManager.LoadScene(gameScene);
        }
    }
}
