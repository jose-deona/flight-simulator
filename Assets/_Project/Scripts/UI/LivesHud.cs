using FlightSimulator.Flight;
using FlightSimulator.Game;
using FlightSimulator.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Lives part of the HUD: the lives left in the panel, and the time to the respawn under the
    /// CRASHED message while the wreck is on screen. Like <see cref="CombatHud"/> it sits next to
    /// <see cref="FlightHud"/> and shows the same plane; planes without <see cref="PlayerLives"/>
    /// (the test scenes) show "-" and a plain CRASHED, and planes with unlimited lives show "-" too.
    /// </summary>
    [RequireComponent(typeof(UIDocument), typeof(FlightHud))]
    public class LivesHud : MonoBehaviour
    {
        private const string LivesLowClass = "lives-value--low";

        private FlightHud flightHud;
        private Label livesValue;
        private Label crashMessage;
        private string crashText;

        // Shown values, so the labels are only rebuilt when they change.
        private int shownLives = int.MinValue;
        private int shownSeconds = int.MinValue;

        // Lives of the shown plane, looked up again only when the plane changes.
        private PlaneController owner;
        private PlayerLives lives;

        private void Awake()
        {
            flightHud = GetComponent<FlightHud>();
        }

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            livesValue = root?.Q<Label>("lives-value");
            crashMessage = root?.Q<Label>("crash-message");

            // Fail fast, like the other HUD parts: a renamed element would otherwise throw every frame.
            if (livesValue == null || crashMessage == null)
            {
                Debug.LogError($"{name}: LivesHud needs the lives-value and crash-message labels in the UXML.", this);
                enabled = false;
                return;
            }

            crashText = crashMessage.text;
        }

        private void LateUpdate()
        {
            PlaneController plane = flightHud.Plane;
            if (plane == null)
            {
                return;
            }

            if (owner != plane)
            {
                owner = plane;
                lives = plane.GetComponent<PlayerLives>();
                shownLives = int.MinValue;
                shownSeconds = int.MinValue;
            }

            int left = lives != null && !lives.IsUnlimited ? lives.Lives : -1;
            if (left != shownLives)
            {
                shownLives = left;
                livesValue.text = left >= 0 ? left.ToString() : "-";
                livesValue.EnableInClassList(LivesLowClass, left == 1 || left == 0);
            }

            if (lives != null && lives.TryGetComponent(out OnlineSpectator spectator) && spectator.Watched != null)
            {
                // Online, out of lives: OnlineHud says who is being watched, and this would cover their plane.
                crashMessage.text = "";
                return;
            }

            int seconds = lives != null && lives.IsWaitingToRespawn ? Mathf.CeilToInt(lives.RespawnTimeLeft) : -1;
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                crashMessage.text = seconds >= 0 ? $"{crashText}\n<size=40%>RESPAWN IN {seconds}</size>" : crashText;
            }
        }
    }
}
