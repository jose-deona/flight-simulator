using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Online
{
    /// <summary>
    /// What is added to the HUD online: the code to give to friends and how many players there are, a
    /// message when someone comes, goes or is shot down, the countdown at the start, the kills and lives of
    /// everyone (<see cref="OnlineScoreboard"/>), and a tag with the name
    /// and the distance over each of the other planes, which in a sky this big are hard to find otherwise.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class OnlineHud : MonoBehaviour
    {
        private const string TagClass = "online-tag";
        private const string RivalTagClass = "online-tag--rival";
        private const string EndedClass = "online-hud--ended";
        private const string NewsVisibleClass = "online-news--visible";

        /// <summary>Puts the scoreboard over the end screen, which darkens everything under it.</summary>
        private const float EndedSortingOrder = 1.5f;

        [Tooltip("Metres above the plane where its tag is drawn.")]
        [SerializeField, Min(0f)] private float tagHeight = 6f;

        [Tooltip("Seconds the messages stay on screen.")]
        [SerializeField, Min(0f)] private float newsTime = 4f;

        private readonly Dictionary<OnlinePlane, Label> tags = new Dictionary<OnlinePlane, Label>();
        private VisualElement tagLayer;
        private Label status;
        private Label news;
        private Label countdown;
        private Label watching;
        private VisualElement hud;
        private OnlineSpectator spectator;
        private OnlineScoreboard scores;
        private OnlinePlane newsPlayer;
        private string newsText;
        private OnlinePlane newsOther;
        private bool newsHasOther;
        private float hideNewsAt;
        private int shownPlayers = -1;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            tagLayer = root?.Q<VisualElement>("online-tags");
            status = root?.Q<Label>("online-status");
            news = root?.Q<Label>("online-news");
            countdown = root?.Q<Label>("online-countdown");
            watching = root?.Q<Label>("online-watching");
            hud = root?.Q<VisualElement>("online-hud");
            VisualElement scoreList = root?.Q<VisualElement>("online-scores");

            // Fail fast, like the other HUD parts: a renamed element would otherwise throw every frame.
            if (tagLayer == null || status == null || news == null || countdown == null || watching == null
                || hud == null || scoreList == null)
            {
                Debug.LogError($"{name}: OnlineHud needs the online-tags, online-status, online-news, online-countdown, online-watching, online-hud and online-scores elements in the UXML.", this);
                enabled = false;
                return;
            }

            scores = new OnlineScoreboard(scoreList);
            tagLayer.Clear();
            tags.Clear();
            shownPlayers = -1;
            OnlinePlane.Joined += OnJoined;
            OnlinePlane.Left += OnLeft;
            OnlineDamage.WentDown += OnWentDown;
        }

        private void OnDisable()
        {
            OnlinePlane.Joined -= OnJoined;
            OnlinePlane.Left -= OnLeft;
            OnlineDamage.WentDown -= OnWentDown;
        }

        private void LateUpdate()
        {
            if (OnlineArena.Current != null && OnlineArena.Current.HasEnded && !hud.ClassListContains(EndedClass))
            {
                // Only the scoreboard is left.
                hud.AddToClassList(EndedClass);
                GetComponent<UIDocument>().sortingOrder = EndedSortingOrder;
            }

            OnlineSession session = OnlineSession.Current;
            if (session == null)
            {
                return;
            }

            if (OnlinePlane.PlayerCount != shownPlayers)
            {
                shownPlayers = OnlinePlane.PlayerCount;
                status.text = $"GAME CODE  {session.Code}      PLAYERS  {shownPlayers}/{session.MaxPlayers}";
            }

            countdown.text = CountdownText(OnlineMatch.Current);
            UpdateNews();
            UpdateWatching();
            scores.Tick(OnlineRules.Current);

            Camera view = Camera.main;
            foreach (OnlinePlane player in OnlinePlane.All)
            {
                if (player != OnlinePlane.Local)
                {
                    UpdateTag(player, view);
                }
            }
        }

        /// <summary>Nothing while flying; before that, who it is waiting for or the seconds left.</summary>
        private static string CountdownText(OnlineMatch match)
        {
            double? left = match != null ? match.TimeToStart : null;
            if (left == null)
            {
                return match != null ? "WAITING FOR THE OTHERS" : "";
            }

            return left > 0d ? Mathf.Min(match.Countdown, Mathf.CeilToInt((float)left)).ToString()
                : left > -1d ? "GO!"
                : "";
        }

        private void UpdateWatching()
        {
            if (spectator == null && (OnlineArena.Current == null || !OnlineArena.Current.Player.TryGetComponent(out spectator)))
            {
                return;
            }

            string text = spectator.Watched != null ? $"OUT OF LIVES. WATCHING {spectator.Watched.Name}" : "";
            if (watching.text != text)
            {
                watching.text = text;
            }
        }

        // The name of whoever has just joined arrives a moment after they do, so it is read every frame.
        // Whoever leaves takes their name with them: then the message stays as it was.
        private void UpdateNews()
        {
            if (newsPlayer != null && (newsOther != null || !newsHasOther))
            {
                news.text = NewsText();
            }

            if (Time.unscaledTime >= hideNewsAt)
            {
                newsPlayer = null;
                newsOther = null;
                newsHasOther = false;
                news.RemoveFromClassList(NewsVisibleClass);
            }
        }

        private string NewsText()
        {
            return newsHasOther ? $"{newsPlayer.Name} {newsText} {newsOther.Name}" : $"{newsPlayer.Name} {newsText}";
        }

        private void UpdateTag(OnlinePlane player, Camera view)
        {
            if (!tags.TryGetValue(player, out Label tag))
            {
                tag = new Label { pickingMode = PickingMode.Ignore };
                tag.AddToClassList(TagClass);
                tagLayer.Add(tag);
                tags.Add(player, tag);
            }

            bool visible = view != null && player.IsFlying && tag.panel != null;
            Vector3 point = visible ? player.Plane.transform.position + Vector3.up * tagHeight : Vector3.zero;
            visible = visible && view.WorldToViewportPoint(point).z > 0f;
            tag.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
            {
                return;
            }

            Vector2 place = RuntimePanelUtils.CameraTransformWorldToPanel(tag.panel, point, view);
            tag.style.left = place.x;
            tag.style.top = place.y;
            OnlineRules rules = OnlineRules.Current;
            tag.EnableInClassList(RivalTagClass, rules != null && rules.HasTeams && OnlinePlane.Local != null
                && rules.SideOf(player) != rules.SideOf(OnlinePlane.Local));
            tag.text = $"{player.Name}\n{DistanceText(Vector3.Distance(view.transform.position, point))}";
        }

        /// <summary>A distance in tens of metres, or in kilometres from one on.</summary>
        public static string DistanceText(float metres)
        {
            return metres < 1000f
                ? $"{Mathf.RoundToInt(metres / 10f) * 10} m"
                : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0} km", metres / 1000f);
        }

        // The AIs come and go to make up the numbers, which is no news.
        private void OnJoined(OnlinePlane player)
        {
            if (!player.IsBot)
            {
                Tell(player, "JOINED");
            }
        }

        private void OnLeft(OnlinePlane player)
        {
            if (tags.TryGetValue(player, out Label tag))
            {
                tag.RemoveFromHierarchy();
                tags.Remove(player);
            }

            if (!player.IsBot)
            {
                Tell(player, "LEFT");
            }
        }

        private void OnWentDown(OnlinePlane player, OnlinePlane shooter)
        {
            if (shooter != null)
            {
                Tell(shooter, "SHOT DOWN", player);
            }
            else
            {
                Tell(player, "CRASHED");
            }
        }

        /// <summary>Shows a message about a player, such as ANA JOINED, or about two, such as ANA SHOT DOWN LEO.</summary>
        private void Tell(OnlinePlane player, string text, OnlinePlane other = null)
        {
            newsPlayer = player;
            newsText = text;
            newsOther = other;
            newsHasOther = other != null;
            news.text = NewsText();
            news.AddToClassList(NewsVisibleClass);
            hideNewsAt = Time.unscaledTime + newsTime;
        }
    }
}
