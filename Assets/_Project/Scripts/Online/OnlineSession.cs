using System;
using System.Threading.Tasks;
using FlightSimulator.Settings;
using FlightSimulator.Web;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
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
        private const string SlowNotice = "COULD NOT CONNECT. CHECK YOUR INTERNET CONNECTION AND TRY AGAIN";

        /// <summary>Seconds to wait for the connection, and then for the host's match to arrive.</summary>
        private const float LongestConnection = 30f;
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
        private Task connecting = Task.CompletedTask;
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

        /// <summary>The name the others see this player with, or empty.</summary>
        public string PlayerName { get; private set; }

        public int MaxPlayers => maxPlayers;

        /// <summary>True once the game has a result. From then on it does not matter if the host leaves.</summary>
        public bool IsOver { get; set; }

        /// <summary>Creates a game and waits in it for the others. It throws an <see cref="OnlineException"/> when it cannot.</summary>
        public static async Task HostAsync(OnlineSession prefab, string playerName)
        {
            OnlineSession session = await OpenAsync(prefab, playerName);
            await session.EnterAsync(async () =>
            {
                session.Code = await session.connector.HostAsync(session.maxPlayers);
                if (!session.ended)
                {
                    Instantiate(session.matchPrefab).GetComponent<NetworkObject>().Spawn();
                }
            });
        }

        /// <summary>Joins the game with that code. It throws an <see cref="OnlineException"/> when it cannot.</summary>
        public static async Task JoinAsync(OnlineSession prefab, string code, string playerName)
        {
            OnlineSession session = await OpenAsync(prefab, playerName);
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

        private static async Task<OnlineSession> OpenAsync(OnlineSession prefab, string playerName)
        {
            if (Current != null)
            {
                Current.Leave();
            }

            await WaitAsync(() => closing.IsCompleted, LongestConnection, SlowNotice);

            OnlineSession session = Instantiate(prefab);
            session.name = prefab.name;
            session.PlayerName = Nickname.Clean(playerName);
            session.network = session.GetComponent<NetworkManager>();
            session.connector = session.connection == Connection.Internet
                ? new RelayConnector()
                : new LocalConnector(session.network);
            UseWebSocketsInBrowser(session.network);
            session.network.OnClientStopped += session.OnStopped;
            Current = session;
            return session;
        }

        /// <summary>
        /// A web page can only connect through web sockets. The other players do not have to: Relay lets each
        /// one connect in their own way.
        /// </summary>
        private static void UseWebSocketsInBrowser(NetworkManager network)
        {
            if (Browser.IsPage && network.TryGetComponent(out UnityTransport transport))
            {
                transport.UseWebSockets = true;
            }
        }

        /// <summary>Connects and waits for the match to arrive; from there on, <see cref="OnlineMatch"/> takes the player to the city when the host starts.</summary>
        private async Task EnterAsync(Func<Task> connect)
        {
            try
            {
                connecting = connect();
                await WaitAsync(() => ended || connecting.IsCompleted, LongestConnection, SlowNotice);
                if (!ended)
                {
                    // Finished already: this only lets out what went wrong.
                    await connecting;
                }

                await WaitAsync(() => ended || stopped || OnlineMatch.Current != null, LongestWait, "THE HOST DOES NOT ANSWER");
                if (!ended && OnlineMatch.Current == null)
                {
                    throw new OnlineException("THE HOST DOES NOT ANSWER");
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
                // The player went back while it was connecting.
                throw new OnlineException("");
            }

            entered = true;
        }

        private static async Task WaitAsync(Func<bool> done, float seconds, string tooLong)
        {
            float giveUpAt = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > giveUpAt)
                {
                    throw new OnlineException(tooLong);
                }

                await Awaitable.NextFrameAsync();
            }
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
                // With the game over there is nothing to lose, and the player may be looking at the result.
                End(IsOver ? null : LostNotice);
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
            closing = CloseAsync(connecting);

            if (reason != null)
            {
                notice = reason;
                SceneManager.LoadScene(menuScene);
            }
        }

        /// <summary>
        /// Tells the others, stops the network and removes this object. A connection that was still being
        /// made cannot be stopped halfway, so this waits for it to finish and then closes it.
        /// </summary>
        private async Task CloseAsync(Task before)
        {
            try
            {
                await before;
            }
            catch (Exception)
            {
                // Whoever was connecting has already told the player.
            }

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
