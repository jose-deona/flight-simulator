using System.Collections.Generic;
using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// Artificial horizon: sky above, ground below, split by a horizon that tilts with the bank
    /// angle and moves down as the nose rises, with a pitch ladder every 10 degrees and a fixed
    /// plane symbol in the middle. It shows the plane's attitude even when the real horizon is
    /// hidden behind buildings or out of view.
    /// </summary>
    public class AttitudeIndicator : CockpitInstrument
    {
        /// <summary>How far the horizon moves for each degree of pitch, in pixels.</summary>
        private const float PixelsPerDegree = 3f;

        private static readonly Color Sky = new Color(0.16f, 0.42f, 0.72f);
        private static readonly Color Ground = new Color(0.45f, 0.3f, 0.16f);
        private static readonly Color Ladder = new Color(1f, 1f, 1f, 0.8f);
        private static readonly Color Symbol = new Color(1f, 0.82f, 0.24f);

        private float pitch;
        private float roll;

        public AttitudeIndicator(float size) : base("ATT", size)
        {
        }

        public override void Refresh(PlaneController plane)
        {
            pitch = plane.Pitch;
            roll = plane.Roll;
            MarkDirtyRepaint();
        }

        protected override void DrawFace(Painter2D painter, Rect area)
        {
            // The ball fills the screen above the name.
            var ball = new Rect(area.x + 6f, area.y + 6f, area.width - 12f, area.height - TitleHeight - 8f);
            Vector2 centre = ball.center;

            // Banking right turns the world the other way: the right end of the horizon goes up.
            float radians = roll * Mathf.Deg2Rad;
            var along = new Vector2(Mathf.Cos(radians), -Mathf.Sin(radians));
            var skyward = new Vector2(-Mathf.Sin(radians), -Mathf.Cos(radians));

            // Nose up: the horizon drops, away from the sky.
            Vector2 horizon = centre - skyward * (pitch * PixelsPerDegree);

            Vector2[] corners =
            {
                new Vector2(ball.xMin, ball.yMin), new Vector2(ball.xMax, ball.yMin),
                new Vector2(ball.xMax, ball.yMax), new Vector2(ball.xMin, ball.yMax),
            };
            Fill(painter, corners, Ground);
            Fill(painter, ClipToHalfPlane(corners, horizon, skyward), Sky);

            DrawLadder(painter, ball, horizon, along, skyward);
            DrawSymbol(painter, centre);
        }

        /// <summary>A short line every 10 degrees of pitch, longer every 20, only where it fits on the ball.</summary>
        private static void DrawLadder(Painter2D painter, Rect ball, Vector2 horizon, Vector2 along, Vector2 skyward)
        {
            for (int degrees = -40; degrees <= 40; degrees += 10)
            {
                if (degrees == 0)
                {
                    continue;
                }

                float halfLength = degrees % 20 == 0 ? 34f : 20f;
                Vector2 middle = horizon + skyward * (degrees * PixelsPerDegree);
                Vector2 from = middle - along * halfLength;
                Vector2 to = middle + along * halfLength;
                if (ball.Contains(from) && ball.Contains(to))
                {
                    Line(painter, from, to, Ladder, 2f);
                }
            }
        }

        /// <summary>The fixed plane: two wings and a dot, always level in the middle.</summary>
        private static void DrawSymbol(Painter2D painter, Vector2 centre)
        {
            Line(painter, centre + new Vector2(-56f, 0f), centre + new Vector2(-18f, 0f), Symbol, 4f);
            Line(painter, centre + new Vector2(-18f, 0f), centre + new Vector2(-10f, 8f), Symbol, 4f);
            Line(painter, centre + new Vector2(56f, 0f), centre + new Vector2(18f, 0f), Symbol, 4f);
            Line(painter, centre + new Vector2(18f, 0f), centre + new Vector2(10f, 8f), Symbol, 4f);

            painter.fillColor = Symbol;
            painter.BeginPath();
            painter.Arc(centre, 4f, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.Fill();
        }

        private static void Fill(Painter2D painter, IReadOnlyList<Vector2> polygon, Color colour)
        {
            if (polygon.Count < 3)
            {
                return;
            }

            painter.fillColor = colour;
            painter.BeginPath();
            painter.MoveTo(polygon[0]);
            for (int i = 1; i < polygon.Count; i++)
            {
                painter.LineTo(polygon[i]);
            }

            painter.ClosePath();
            painter.Fill();
        }

        /// <summary>
        /// The part of a convex polygon on the side of a line that <paramref name="normal"/> points
        /// to (Sutherland–Hodgman with a single edge), so the sky never spills out of the ball.
        /// </summary>
        private static List<Vector2> ClipToHalfPlane(IReadOnlyList<Vector2> polygon, Vector2 pointOnLine, Vector2 normal)
        {
            var clipped = new List<Vector2>(polygon.Count + 1);
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Count];
                float sideA = Vector2.Dot(a - pointOnLine, normal);
                float sideB = Vector2.Dot(b - pointOnLine, normal);

                if (sideA >= 0f)
                {
                    clipped.Add(a);
                }

                if ((sideA >= 0f) != (sideB >= 0f))
                {
                    clipped.Add(a + (b - a) * (sideA / (sideA - sideB)));
                }
            }

            return clipped;
        }
    }
}
