using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// Compass rose that turns under a fixed mark at the top, so the heading is read where the
    /// mark points: ticks every 10 degrees, longer every 30, the cardinal points as letters
    /// (N in red) and the heading in digits in the middle.
    /// </summary>
    public class HeadingIndicator : CockpitInstrument
    {
        private static readonly string[] CardinalNames = { "N", "E", "S", "W" };

        private readonly Label[] cardinals = new Label[4];
        private readonly Label digits;
        private float heading;
        private int shownHeading = int.MinValue;

        public HeadingIndicator(float size) : base("HDG", size)
        {
            for (int i = 0; i < cardinals.Length; i++)
            {
                cardinals[i] = AddLabel(CardinalNames[i], 22f, i == 0 ? Warning : Ink, 30f);
            }

            digits = AddLabel("000", 26f, Ink, 80f);
            PlaceLabel(digits, DialCentre);
        }

        public override void Refresh(PlaneController plane)
        {
            heading = plane.Heading;

            // The letters sit inside the ticks and turn with the rose.
            for (int i = 0; i < cardinals.Length; i++)
            {
                PlaceLabel(cardinals[i], DialCentre + Direction(i * 90f - heading) * (DialRadius - 30f));
            }

            int rounded = Mathf.RoundToInt(heading) % 360;
            if (rounded != shownHeading)
            {
                shownHeading = rounded;
                digits.text = rounded.ToString("000");
            }

            MarkDirtyRepaint();
        }

        protected override void DrawFace(Painter2D painter, Rect area)
        {
            Vector2 centre = DialCentre;
            float radius = DialRadius;
            Circle(painter, centre, radius, DimInk, 2f);

            for (int bearing = 0; bearing < 360; bearing += 10)
            {
                bool major = bearing % 30 == 0;
                Vector2 direction = Direction(bearing - heading);
                Line(painter, centre + direction * radius, centre + direction * (radius - (major ? 14f : 7f)), Ink, major ? 3f : 2f);
            }

            // Fixed mark at the top: the heading is read here.
            painter.fillColor = Warning;
            painter.BeginPath();
            painter.MoveTo(centre + new Vector2(0f, -radius + 2f));
            painter.LineTo(centre + new Vector2(-9f, -radius - 10f));
            painter.LineTo(centre + new Vector2(9f, -radius - 10f));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
