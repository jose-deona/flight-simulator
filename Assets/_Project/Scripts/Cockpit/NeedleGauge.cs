using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// Round dial with a needle and the exact value in digits, for anything read as a single
    /// number. Subclasses only say which number (<see cref="ReadValue"/>), its scale and its
    /// unit; the dial, the ticks, the numbers and the needle are drawn here.
    /// </summary>
    public abstract class NeedleGauge : CockpitInstrument
    {
        private readonly float fullScale;
        private readonly int divisions;
        private readonly float sweep;
        private readonly bool wraps;
        private readonly string unit;
        private readonly Label digits;
        private int shownValue = int.MinValue;

        /// <param name="title">Name under the dial.</param>
        /// <param name="unit">Unit after the digits.</param>
        /// <param name="fullScale">Value at the end of the scale (or of one turn, if it wraps).</param>
        /// <param name="divisions">Numbered ticks between 0 and the full scale.</param>
        /// <param name="numberScale">The tick numbers are the value divided by this (10 shows 0, 20, 40 for 0, 200, 400).</param>
        /// <param name="sweep">Degrees the needle turns from 0 to the full scale.</param>
        /// <param name="wraps">True for a needle that keeps going round, like the hand of an altimeter.</param>
        protected NeedleGauge(string title, string unit, float size, float fullScale, int divisions, float numberScale, float sweep, bool wraps)
            : base(title, size)
        {
            this.unit = unit;
            this.fullScale = fullScale;
            this.divisions = Mathf.Max(1, divisions);
            this.sweep = sweep;
            this.wraps = wraps;

            // A full turn would put the last number on top of the first.
            int numbers = wraps ? this.divisions : this.divisions + 1;
            for (int i = 0; i < numbers; i++)
            {
                float value = fullScale * i / this.divisions;
                Label number = AddLabel(Mathf.RoundToInt(value / numberScale).ToString(), 16f, Ink, 40f);
                PlaceLabel(number, DialCentre + Direction(AngleFor(value)) * (DialRadius - 30f));
            }

            digits = AddLabel("0", 20f, Ink, 120f);
            PlaceLabel(digits, DialCentre + new Vector2(0f, DialRadius * 0.45f));
        }

        /// <summary>Current value shown by the needle and the digits.</summary>
        protected float Value { get; private set; }

        /// <summary>The number this gauge shows, read from the plane.</summary>
        protected abstract float ReadValue(PlaneController plane);

        public override void Refresh(PlaneController plane)
        {
            Value = ReadValue(plane);

            int rounded = Mathf.RoundToInt(Value);
            if (rounded != shownValue)
            {
                shownValue = rounded;
                digits.text = $"{rounded} {unit}";
            }

            MarkDirtyRepaint();
        }

        /// <summary>
        /// Angle of the needle for a value, clockwise from straight up. Scales that do not wrap
        /// are centred on the top, so 0 sits at the bottom left and the full scale at the bottom right.
        /// </summary>
        protected float AngleFor(float value)
        {
            if (wraps)
            {
                return Mathf.Repeat(value, fullScale) / fullScale * 360f;
            }

            return -sweep * 0.5f + Mathf.Clamp01(value / fullScale) * sweep;
        }

        protected override void DrawFace(Painter2D painter, Rect area)
        {
            Vector2 centre = DialCentre;
            float radius = DialRadius;
            Circle(painter, centre, radius, DimInk, 2f);
            DrawBands(painter, centre, radius);

            // Numbered ticks, with a short one half way between them.
            for (int i = 0; i <= divisions * 2; i++)
            {
                if (wraps && i == divisions * 2)
                {
                    break;
                }

                bool major = i % 2 == 0;
                Vector2 direction = Direction(AngleFor(fullScale * i / (divisions * 2f)));
                Line(painter, centre + direction * radius, centre + direction * (radius - (major ? 14f : 7f)), Ink, major ? 3f : 2f);
            }

            Vector2 needle = Direction(AngleFor(Value));
            Line(painter, centre - needle * 12f, centre + needle * (radius - 10f), Color.white, 4f);

            painter.fillColor = Color.white;
            painter.BeginPath();
            painter.Arc(centre, 6f, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.Fill();
        }

        /// <summary>Coloured arcs along the scale, drawn under the ticks. None by default.</summary>
        protected virtual void DrawBands(Painter2D painter, Vector2 centre, float radius)
        {
        }

        /// <summary>A thick arc along the scale between two values, just inside the rim.</summary>
        protected void Band(Painter2D painter, Vector2 centre, float radius, float from, float to, Color colour)
        {
            // Painter2D measures angles from the right (+x), clockwise on screen; ours start at the top.
            painter.strokeColor = colour;
            painter.lineWidth = 6f;
            painter.lineCap = LineCap.Butt;
            painter.BeginPath();
            painter.Arc(centre, radius - 4f, Angle.Degrees(AngleFor(from) - 90f), Angle.Degrees(AngleFor(to) - 90f));
            painter.Stroke();
        }
    }
}
