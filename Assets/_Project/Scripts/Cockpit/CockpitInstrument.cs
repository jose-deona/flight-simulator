using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// Base of the cockpit instruments: a square screen with a dark face, a rounded frame and its
    /// name at the bottom, in the green of the HUD. Subclasses draw their face with vector shapes
    /// in <see cref="DrawFace"/> and update what they show in <see cref="Refresh"/>.
    /// </summary>
    public abstract class CockpitInstrument : VisualElement, ICockpitInstrument
    {
        protected const float BorderWidth = 2f;

        /// <summary>Space kept at the bottom of the screen for the instrument's name.</summary>
        protected const float TitleHeight = 22f;

        protected static readonly Color Ink = new Color(0.47f, 1f, 0.67f);
        protected static readonly Color DimInk = new Color(0.47f, 1f, 0.67f, 0.45f);
        protected static readonly Color Warning = new Color(1f, 0.31f, 0.24f);
        protected static readonly Color Face = new Color(0.03f, 0.05f, 0.07f);

        protected CockpitInstrument(string title, float size)
        {
            Size = size;
            pickingMode = PickingMode.Ignore;
            style.width = size;
            style.height = size;
            style.backgroundColor = Face;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = BorderWidth;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = DimInk;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 12f;
            style.overflow = Overflow.Hidden;

            Label titleLabel = AddLabel(title, 14f, DimInk, InnerSize);
            titleLabel.style.left = 0f;
            titleLabel.style.bottom = 4f;

            generateVisualContent += context =>
            {
                if (contentRect.width > 0f && contentRect.height > 0f)
                {
                    DrawFace(context.painter2D, contentRect);
                }
            };
        }

        /// <summary>Width and height of the instrument, frame included, in pixels.</summary>
        protected float Size { get; }

        /// <summary>Width and height inside the frame: the area children and drawings are placed in.</summary>
        protected float InnerSize => Size - 2f * BorderWidth;

        /// <summary>Centre of the dial, a little above the middle to leave room for the name.</summary>
        protected Vector2 DialCentre => new Vector2(InnerSize * 0.5f, (InnerSize - TitleHeight) * 0.5f + 4f);

        /// <summary>Radius of the dial, fitting above the name.</summary>
        protected float DialRadius => (InnerSize - TitleHeight) * 0.5f - 8f;

        public abstract void Refresh(PlaneController plane);

        /// <summary>Draws the face of the instrument inside <paramref name="area"/>.</summary>
        protected virtual void DrawFace(Painter2D painter, Rect area)
        {
        }

        /// <summary>Adds a label of a fixed width, centred text, placed later with <see cref="PlaceLabel"/>.</summary>
        protected Label AddLabel(string text, float fontSize, Color colour, float width)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.width = width;
            label.style.height = fontSize + 6f;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0f;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0f;
            label.style.fontSize = fontSize;
            label.style.color = colour;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(label);
            return label;
        }

        /// <summary>Centres a label made with <see cref="AddLabel"/> on a point inside the frame.</summary>
        protected static void PlaceLabel(Label label, Vector2 centre)
        {
            label.style.left = centre.x - label.style.width.value.value * 0.5f;
            label.style.top = centre.y - label.style.height.value.value * 0.5f;
        }

        /// <summary>Unit vector on screen for an angle measured clockwise from straight up, in degrees.</summary>
        protected static Vector2 Direction(float degreesFromUp)
        {
            float radians = degreesFromUp * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(radians), -Mathf.Cos(radians));
        }

        protected static void Line(Painter2D painter, Vector2 from, Vector2 to, Color colour, float width)
        {
            painter.strokeColor = colour;
            painter.lineWidth = width;
            painter.lineCap = LineCap.Round;
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();
        }

        protected static void Circle(Painter2D painter, Vector2 centre, float radius, Color colour, float width)
        {
            painter.strokeColor = colour;
            painter.lineWidth = width;
            painter.BeginPath();
            painter.Arc(centre, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.ClosePath();
            painter.Stroke();
        }
    }
}
