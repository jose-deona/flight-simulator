using FlightSimulator.Cameras;
using FlightSimulator.Flight;
using FlightSimulator.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// The HUD's minimap on a cockpit screen: the picture of the <see cref="MinimapCamera"/>
    /// that follows the same plane, heading-up, with the plane in the middle. It shares that
    /// camera instead of rendering the city a second time; with no minimap camera on the
    /// plane the screen stays dark.
    /// </summary>
    public class MinimapScreen : CockpitInstrument
    {
        private readonly VisualElement picture;
        private MinimapCamera source;

        public MinimapScreen(float size) : base("MAP", size)
        {
            float diameter = DialRadius * 2f;
            picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.style.position = Position.Absolute;
            picture.style.left = DialCentre.x - DialRadius;
            picture.style.top = DialCentre.y - DialRadius;
            picture.style.width = diameter;
            picture.style.height = diameter;
            picture.style.borderTopLeftRadius = picture.style.borderTopRightRadius =
                picture.style.borderBottomLeftRadius = picture.style.borderBottomRightRadius = DialRadius;
            picture.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            picture.style.borderTopWidth = picture.style.borderBottomWidth = picture.style.borderLeftWidth = picture.style.borderRightWidth = 2f;
            picture.style.borderTopColor = picture.style.borderBottomColor = picture.style.borderLeftColor = picture.style.borderRightColor = DimInk;
            Add(picture);

            var planeIcon = new MinimapPlaneIcon();
            planeIcon.style.position = Position.Absolute;
            planeIcon.style.width = 16f;
            planeIcon.style.height = 20f;
            planeIcon.style.left = DialCentre.x - 8f;
            planeIcon.style.top = DialCentre.y - 10f;
            planeIcon.style.color = Ink;
            Add(planeIcon);
        }

        public override void Refresh(PlaneController plane)
        {
            // The camera is created by the HUD; look it up again until it exists or if the plane changes.
            if (source == null || source.Target != plane)
            {
                MinimapCamera found = MinimapCamera.FindFor(plane);
                if (found != source)
                {
                    source = found;
                    picture.style.backgroundImage = source != null
                        ? new StyleBackground(Background.FromRenderTexture(source.Texture))
                        : new StyleBackground(StyleKeyword.None);
                }
            }
        }
    }
}
