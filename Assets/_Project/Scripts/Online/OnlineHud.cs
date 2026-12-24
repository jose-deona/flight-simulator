using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Online
{
    /// <summary>
    /// What is added to the HUD online: the code to give to friends and how many players there are, a
    /// message when someone comes or goes, and a tag with the number and the distance over each of the
    /// other planes, which in a sky this big are hard to find otherwise.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class OnlineHud : MonoBehaviour
    {
        private const string TagClass = "online-tag";
        private const string NewsVisibleClass = "online-news--visible";

        [Tooltip("Metres above the plane where its tag is drawn.")]
        [SerializeField, Min(0f)] private float tagHeight = 6f;

        [Tooltip("Seconds the messages stay on screen.")]
        [SerializeField, Min(0f)] private float newsTime = 4f;

        private readonly Dictionary<OnlinePlane, Label> tags = new Dictionary<OnlinePlane, Label>();
        private VisualElement tagLayer;
        private Label status;
        private Label news;
        private float hideNewsAt;
        private int shownPlayers = -1;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            tagLayer = root?.Q<VisualElement>("online-tags");
            status = root?.Q<Label>("online-status");
            news = root?.Q<Label>("online-news");

            // Fail fast, like the other HUD parts: a renamed element would otherwise throw every frame.
            if (tagLayer == null || status == null || news == null)
            {
                Debug.LogError($"{name}: OnlineHud needs the online-tags, online-status and online-news elements in the UXML.", this);
                enabled = false;
                return;
            }

            tagLayer.Clear();
            tags.Clear();
            shownPlayers = -1;
            OnlinePlane.Joined += OnJoined;
            OnlinePlane.Left += OnLeft;
        }

        private void OnDisable()
        {
            OnlinePlane.Joined -= OnJoined;
            OnlinePlane.Left -= OnLeft;
        }

        private void LateUpdate()
        {
            OnlineSession session = OnlineSession.Current;
            if (session == null)
            {
                return;
            }

            if (OnlinePlane.All.Count != shownPlayers)
            {
                shownPlayers = OnlinePlane.All.Count;
                status.text = $"GAME CODE  {session.Code}      PLAYERS  {shownPlayers}/{session.MaxPlayers}";
            }

            if (Time.time >= hideNewsAt)
            {
                news.RemoveFromClassList(NewsVisibleClass);
            }

            Camera view = Camera.main;
            foreach (OnlinePlane player in OnlinePlane.All)
            {
                if (player != OnlinePlane.Local)
                {
                    UpdateTag(player, view);
                }
            }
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

            RemotePlane plane = player.Remote;
            bool visible = view != null && plane != null && !plane.HasCrashed && tag.panel != null;
            Vector3 point = visible ? plane.transform.position + Vector3.up * tagHeight : Vector3.zero;
            visible = visible && view.WorldToViewportPoint(point).z > 0f;
            tag.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
            {
                return;
            }

            Vector2 place = RuntimePanelUtils.CameraTransformWorldToPanel(tag.panel, point, view);
            tag.style.left = place.x;
            tag.style.top = place.y;
            tag.text = $"PLAYER {player.Number}\n{DistanceText(Vector3.Distance(view.transform.position, point))}";
        }

        /// <summary>A distance in tens of metres, or in kilometres from one on.</summary>
        public static string DistanceText(float metres)
        {
            return metres < 1000f
                ? $"{Mathf.RoundToInt(metres / 10f) * 10} m"
                : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0} km", metres / 1000f);
        }

        private void OnJoined(OnlinePlane player)
        {
            Tell($"PLAYER {player.Number} JOINED");
        }

        private void OnLeft(OnlinePlane player)
        {
            if (tags.TryGetValue(player, out Label tag))
            {
                tag.RemoveFromHierarchy();
                tags.Remove(player);
            }

            Tell($"PLAYER {player.Number} LEFT");
        }

        private void Tell(string text)
        {
            news.text = text;
            news.AddToClassList(NewsVisibleClass);
            hideNewsAt = Time.time + newsTime;
        }
    }
}
