using System.Collections.Generic;
using FlightSimulator.Combat;
using FlightSimulator.Flight;
using FlightSimulator.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.UI
{
    /// <summary>
    /// Allies part of the HUD: a blue tag with the name and the distance over every living plane on
    /// the same <see cref="Team"/> as the player's, in both views, so nobody chases a friend. With no
    /// allies it shows nothing, and online neither, as every plane there has its tag (<see cref="OnlineHud"/>).
    /// It shows the same plane as <see cref="FlightHud"/>.
    /// </summary>
    [RequireComponent(typeof(UIDocument), typeof(FlightHud))]
    public class AlliesHud : MonoBehaviour
    {
        private const string TagClass = "ally-tag";

        [Tooltip("Metres over the plane at which its tag is drawn.")]
        [SerializeField] private float heightAbovePlane = 6f;

        private readonly List<Label> tags = new List<Label>();
        private FlightHud flightHud;
        private VisualElement hud;

        private void Awake()
        {
            flightHud = GetComponent<FlightHud>();
        }

        private void OnEnable()
        {
            hud = GetComponent<UIDocument>().rootVisualElement?.Q<VisualElement>("hud");
            tags.Clear();
            if (hud == null)
            {
                Debug.LogError($"{name}: AlliesHud needs the hud element in the UXML.", this);
                enabled = false;
            }
        }

        private void OnDisable()
        {
            foreach (Label allyTag in tags)
            {
                allyTag.RemoveFromHierarchy();
            }

            tags.Clear();
        }

        private void LateUpdate()
        {
            PlaneController plane = flightHud.Plane;
            Camera view = Camera.main;
            int used = 0;
            if (plane != null && view != null && hud.panel != null && OnlineArena.Current == null)
            {
                foreach (Health other in Health.Active)
                {
                    if (other.IsDead || !Team.AreAllies(plane, other))
                    {
                        continue;
                    }

                    Vector3 point = other.transform.position + Vector3.up * heightAbovePlane;
                    if (view.WorldToViewportPoint(point).z <= 0f)
                    {
                        continue;
                    }

                    Label allyTag = GetTag(used++);
                    float distance = Vector3.Distance(plane.transform.position, other.transform.position);
                    allyTag.text = $"{other.name.ToUpperInvariant()}\n{distance / 1000f:0.0} km";
                    Vector2 place = RuntimePanelUtils.CameraTransformWorldToPanel(hud.panel, point, view);
                    allyTag.style.left = place.x;
                    allyTag.style.top = place.y;
                }
            }

            for (int i = used; i < tags.Count; i++)
            {
                tags[i].style.display = DisplayStyle.None;
            }
        }

        private Label GetTag(int index)
        {
            if (index == tags.Count)
            {
                var created = new Label { pickingMode = PickingMode.Ignore };
                created.AddToClassList(TagClass);

                // Under the rest of the HUD, so a tag never covers a warning or a readout.
                hud.Insert(0, created);
                tags.Add(created);
            }

            Label found = tags[index];
            found.style.display = DisplayStyle.Flex;
            return found;
        }
    }
}
