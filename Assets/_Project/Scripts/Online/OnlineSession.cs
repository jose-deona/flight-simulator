using System;
using System.Threading.Tasks;
using FlightSimulator.Settings;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlightSimulator.Online
{
    /// <summary>
    /// An online game from this player's side: it is created when they host or join one and it goes away
    /// when they leave. One of the players is the host, so there is no server to pay for: the others are
    /// connected to it, and when it leaves the game is over for everyone.
    ///
    /// The connection itself is up to an <see cref="IMatchConnector"/>. While there is no session,
    /// nothing of the network exists, and the game is the one-player game it has always been.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    [RequireComponent(typeof(NetworkManager))]
    public class OnlineSession : MonoBehaviour
    {
        /// <summary>How the players connect.</summary>
        public enum Connection
        {
            [Tooltip("Over the internet, with Unity Relay and a code.")]
            Internet,

            [Tooltip("Between two copies of the game on this computer, for testing. It needs neither internet nor Unity Cloud.")]
            ThisComputer,
        }

        private const string LostNotice = "THE HOST LEFT THE GAME OR THE CONNECTION WAS LOST";
        private const float LongestWait = 15f;

        [Tooltip("Internet for the real game. This Computer to test two copies on one PC.")]
        [SerializeField] private Connection connection = Connection.Internet;

        [Tooltip("What the players share, spawned by the host (OnlineMatch prefab).")]
        [SerializeField] private OnlineMatch matchPrefab;

        [Tooltip("Most players in a game, counting the host.")]
        [SerializeField, Range(2, 10)] private int maxPlayers = 8;

        [Tooltip("Scene to go back to when the game is over.")]
        [SerializeField] private string menuScene = "MainMenu";

        private NetworkManager network;
        private IMatchConnector connector;
        private bool entered;
        private bool stopped;
        private bool ended;

        /// <summary>The last session closing down. The next one waits for it: there can only be one network at a time.</summary>
        private static Task closing = Task.CompletedTask;

        private static string notice;

        /// <summary>The game this player is in, or null when playing alone.</summary>
        public static OnlineSession Current { get; private set; }

        /// <summary>True from the moment the player starts to host or join until they leave.</summary>
        public static bool IsOnline => Current != null;

        /// <summary>True when an online game ended without the player asking for it and they have not been told yet.</summary>
        public static bool HasNotice => !string.IsNullOrEmpty(notice);

        /// <summary>The code the others join this game with.</summary>
        public string Code { get; private set; }

        public int MaxPlayers => maxPlayers;

        /// <summary>Creates a game and goes into it. It throws an <see cref="OnlineException"/> when it cannot.</summary>
        public static async Task HostAsync(OnlineSession prefab)
        {
            OnlineSession session = await OpenAsync(prefab);
            await session.EnterAsync(async () =>
            {
                session.Code = await session.connector.HostAsync(session.maxPlayers);
                if (!session.ended)
                {
                    Instantiate(session.matchPrefab).GetComponent<NetworkObject>().Spawn();
                }
            });
        }

        /// <summary>Joins the game with that code and goes into it. It throws an <see cref="OnlineException"/> when it cannot.</summary>
        public static async Task JoinAsync(OnlineSession prefab, string code)
        {
            OnlineSession session = await OpenAsync(prefab);
            session.Code = code;
            await session.EnterAsync(() => session.connector.JoinAsync(code));
        }

        /// <summary>What happened to the last game, to tell the player once, or null.</summary>
        public static string TakeNotice()
        {
            string taken = notice;
            notice = null;
            return taken;
        }

        /// <summary>Leaves the game. The host closes it for everyone.</summary>
        public void Leave()
        {
            End(null);
        }

        private static async Task<OnlineSession> OpenAsync(OnlineSession prefab)
        {
            Current?.Leave();
            await closing;

            OnlineSession session = Instantiate(prefab);
            session.name = prefab.name;
            session.network = session.GetComponent<NetworkManager>();
            session.connector = session.connection == Connection.Internet
                ? new RelayConnector()
                : new LocalConnector(session.network);
            session.network.OnClientStopped += session.OnStopped;
            Current = session;
            return session;
        }

        /// <summary>Connects and waits for the match to arrive; from there on, <see cref="OnlineMatch"/> opens the city.</summary>
        private async Task EnterAsync(Func<Task> connect)
        {
            try
            {
                await connect();

                float giveUpAt = Time.realtimeSinceStartup + LongestWait;
                while (!ended && OnlineMatch.Current == null)
                {
                    if (stopped || Time.realtimeSinceStartup > giveUpAt)
                    {
                        throw new OnlineException("THE HOST DOES NOT ANSWER");
                    }

                    await Awaitable.NextFrameAsync();
                }
            }
            catch (OnlineException)
            {
                bool cancelled = ended;
                End(null);
                if (!cancelled)
                {
                    throw;
                }
            }

            if (ended)
            {
                // The player went back while it was connecting: there may be something open by now.
                closing = CloseAsync(closing);
                throw new OnlineException("");
            }

            entered = true;
        }

        private void Update()
        {
            if (!ended && network != null && network.IsListening)
            {
                OnlineClock.Tick(network);
            }
        }

        // The network has stopped without the player asking for it. In the middle of a game they have to be
        // told; while still connecting, EnterAsync tells them.
        private void OnStopped(bool wasHost)
        {
            stopped = true;
            if (entered)
            {
                End(LostNotice);
            }
        }

        // The game window is closing: there is no menu to go back to, only the others to tell.
        private void OnApplicationQuit()
        {
            if (!ended)
            {
                ended = true;
                network.OnClientStopped -= OnStopped;
                closing = CloseAsync(Task.CompletedTask);
            }
        }

        private void End(string reason)
        {
            if (ended)
            {
                return;
            }

            ended = true;
            network.OnClientStopped -= OnStopped;
            if (Current == this)
            {
                Current = null;
            }

            MatchWorld.Seed = null;
            closing = CloseAsync(Task.CompletedTask);

            if (reason != null)
            {
                notice = reason;
                SceneManager.LoadScene(menuScene);
            }
        }

        /// <summary>Tells the others, stops the network and removes this object.</summary>
        private async Task CloseAsync(Task before)
        {
            await before;
            try
            {
                await connector.LeaveAsync();
            }
            catch (Exception reason)
            {
                // The game is over on this side whatever the service says, for example without internet.
                Debug.LogWarning($"The online game did not close cleanly: {reason.Message}");
            }

            if (this == null)
            {
                return;
            }

            network.Shutdown();
            while (network != null && network.ShutdownInProgress)
            {
                await Awaitable.NextFrameAsync();
            }

            if (this != null)
            {
                Destroy(gameObject);
                await Awaitable.NextFrameAsync();
            }
        }

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            closing = Task.CompletedTask;
            notice = null;
            Current = null;
        }
    }
}
