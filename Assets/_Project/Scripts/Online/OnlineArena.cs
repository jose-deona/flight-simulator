using FlightSimulator.City;
using FlightSimulator.Flight;
using FlightSimulator.Game;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Gets the city ready for an online game, before anything in it starts. Playing alone it does
    /// nothing. Online the enemies of the mission are taken away, as the AIs are up to
    /// <see cref="OnlineBots"/>, the lives and the result are up to <see cref="OnlineRules"/>, the menu does
    /// not stop time, and each player starts from a different side of the city, all at the same moment.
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

        [Tooltip("The city, so the same buildings fall for everyone.")]
        [SerializeField] private CityGenerator city;

        [Tooltip("Objects that are only there when playing alone: the enemies.")]
        [SerializeField] private GameObject[] soloObjects = new GameObject[0];

        [Tooltip("Components that are only on when playing alone: the score, the enemies' brains and the setup of the game modes.")]
        [SerializeField] private Behaviour[] soloComponents = new Behaviour[0];

        [Tooltip("Objects that are only there online: the online HUD.")]
        [SerializeField] private GameObject[] onlineObjects = new GameObject[0];

        [Tooltip("Middle of the city. The players start around it, as far as the plane is in the scene, flying towards it.")]
        [SerializeField] private Transform cityCentre;

        /// <summary>Degrees around the city each player starts at: the first two face to face, and the next ones in the widest gap left.</summary>
        private static readonly float[] StartAngles =
        {
            0f, 180f, 90f, 270f, 45f, 225f, 135f, 315f, 22.5f, 202.5f, 112.5f, 292.5f, 67.5f, 247.5f, 157.5f, 337.5f,
        };

        private Pose sceneStart;

        /// <summary>The city of the online game being played, or null in the menu and playing alone.</summary>
        public static OnlineArena Current { get; private set; }

        /// <summary>The plane flown at this computer.</summary>
        public PlaneController Player => player;

        /// <summary>True once the end screen is up.</summary>
        public bool HasEnded => match.HasEnded;

        /// <summary>Middle of the city.</summary>
        public Transform CityCentre => cityCentre;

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
            if (OnlineRules.Current != null)
            {
                player.GetComponent<PlayerLives>().StartWith(OnlineRules.Current.PlayerLives);
            }

            player.gameObject.AddComponent<OnlineSpectator>();

            // PlaneRespawn has not looked at where the plane is yet, so it will come back here too.
            sceneStart = new Pose(player.transform.position, player.transform.rotation);
            GoTo(StartOf(OnlinePlane.Local.Number));
        }

        private void Start()
        {
            if (Current == this)
            {
                match.WaitToStart();
                if (OnlineMatch.Current != null)
                {
                    OnlineMatch.Current.GetComponent<OnlineCity>().TakeCity(city);
                }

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

        /// <summary>Ends the game on this computer with the result for this player. Only the first call counts.</summary>
        public void End(MatchResult result, string description)
        {
            if (OnlineSession.Current != null)
            {
                OnlineSession.Current.IsOver = true;
            }

            match.EndShared(result, description);
        }

        /// <summary>Where a pilot starts: where the plane is in the scene, turned around the city by their number.</summary>
        public Pose StartOf(int number)
        {
            Quaternion turn = Quaternion.AngleAxis(StartAngle(number), Vector3.up);
            Vector3 centre = cityCentre.position;
            return new Pose(centre + turn * (sceneStart.position - centre), turn * sceneStart.rotation);
        }

        /// <summary>Moves the player's plane. The body has to move too, or it would take the plane back.</summary>
        private void GoTo(Pose start)
        {
            player.transform.SetPositionAndRotation(start.position, start.rotation);
            Rigidbody body = player.GetComponent<Rigidbody>();
            body.position = start.position;
            body.rotation = start.rotation;
        }

        /// <summary>Where around the city a pilot starts, in degrees from where the plane is in the scene.</summary>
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
