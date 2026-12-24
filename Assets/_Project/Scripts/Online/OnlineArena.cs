using FlightSimulator.Flight;
using FlightSimulator.Game;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Gets the city ready for an online game, before anything in it starts. Playing alone it does
    /// nothing. Online, for now, is free flight: there are no enemies, the weapons are off, crashing
    /// costs no lives, the menu does not stop time and each player starts in a different place.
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

        [Tooltip("Components that are only on when playing alone: the weapons and the enemies' brains.")]
        [SerializeField] private Behaviour[] soloComponents = new Behaviour[0];

        [Tooltip("Objects that are only there online: the online HUD.")]
        [SerializeField] private GameObject[] onlineObjects = new GameObject[0];

        [Tooltip("Metres between the starting places of two players, side by side.")]
        [SerializeField, Min(0f)] private float startSpacing = 60f;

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
            Transform start = player.transform;
            start.position += start.right * StartOffset(OnlinePlane.Local.Number, startSpacing);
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

        /// <summary>How far to the right a player starts: the first in the middle and the others at both sides of it, in turns.</summary>
        public static float StartOffset(int number, float spacing)
        {
            int place = number / 2;
            return (number % 2 == 0 ? place : -place) * spacing;
        }

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Current = null;
        }
    }
}
