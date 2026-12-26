using FlightSimulator.Flight;
using FlightSimulator.Game;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Gets the city ready for an online game, before anything in it starts. Playing alone it does
    /// nothing. Online, for now, the players only fight each other: there are no AI enemies, going down
    /// costs no lives, the menu does not stop time, and each player starts from a different side of the city,
    /// all at the same moment.
    ///
    /// The rest of the game does not know that there is a network: this is the only object in the scene
    /// that does, and it only uses what the others already offer.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class OnlineArena : MonoBehaviour
    {
        [Tooltip("The player's plane.")]
        [SerializeField] private PlaneController player;

        [SerializeField] private MatchManager match;

        [Tooltip("Objects that are only there when playing alone: the enemies.")]
        [SerializeField] private GameObject[] soloObjects = new GameObject[0];

        [Tooltip("Components that are only on when playing alone: the score, the enemies' brains and the setup of the game modes.")]
        [SerializeField] private Behaviour[] soloComponents = new Behaviour[0];

        [Tooltip("Objects that are only there online: the online HUD.")]
        [SerializeField] private GameObject[] onlineObjects = new GameObject[0];

        [Tooltip("Middle of the city. The players start around it, as far as the plane is in the scene, flying towards it.")]
        [SerializeField] private Transform cityCentre;

        /// <summary>Degrees around the city each player starts at: the first two face to face, and the next ones in the widest gap left.</summary>
        private static readonly float[] StartAngles = { 0f, 180f, 90f, 270f, 45f, 225f, 135f, 315f, 22.5f, 202.5f };

        /// <summary>The city of the online game being played, or null in the menu and playing alone.</summary>
        public static OnlineArena Current { get; private set; }

        /// <summary>The plane flown at this computer.</summary>
        public PlaneController Player => player;

        private void Awake()
        {
            bool online = OnlineSession.IsOnline && OnlinePlane.Local != null;
            foreach (GameObject onlineObject in onlineObjects)
            {
                onlineObject.SetActive(online);
            }

            if (!online)
            {
                return;
            }

            Current = this;
            foreach (GameObject soloObject in soloObjects)
            {
                soloObject.SetActive(false);
            }

            foreach (Behaviour soloComponent in soloComponents)
            {
                soloComponent.enabled = false;
            }

            match.IsShared = true;
            player.GetComponent<PlayerLives>().IsUnlimited = true;

            // PlaneRespawn has not looked at where the plane is yet, so it will come back here too.
            GoToStart(StartAngle(OnlinePlane.Local.Number));
        }

        private void Start()
        {
            if (Current == this)
            {
                match.WaitToStart();
                OnlinePlane.Local.EnterCity();
            }
        }

        private void Update()
        {
            if (Current == this && match.IsWaiting && OnlineMatch.Current != null && OnlineMatch.Current.TimeToStart <= 0d)
            {
                match.Begin();
            }
        }

        // Whichever way the player leaves the city, they leave the game.
        private void OnDestroy()
        {
            if (Current != this)
            {
                return;
            }

            Current = null;
            if (OnlineSession.Current != null)
            {
                OnlineSession.Current.Leave();
            }
        }

        /// <summary>Turns the player's plane around the city. The body has to move too, or it would take the plane back.</summary>
        private void GoToStart(float angle)
        {
            Transform plane = player.transform;
            Quaternion turn = Quaternion.AngleAxis(angle, Vector3.up);
            Vector3 position = cityCentre.position + turn * (plane.position - cityCentre.position);
            Quaternion rotation = turn * plane.rotation;

            plane.SetPositionAndRotation(position, rotation);
            Rigidbody body = player.GetComponent<Rigidbody>();
            body.position = position;
            body.rotation = rotation;
        }

        /// <summary>Where around the city a player starts, in degrees from where the plane is in the scene.</summary>
        public static float StartAngle(int number)
        {
            return StartAngles[(number - 1) % StartAngles.Length];
        }

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Current = null;
        }
    }
}
