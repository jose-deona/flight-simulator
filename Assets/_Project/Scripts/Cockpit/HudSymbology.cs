using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// The symbols of the head-up display, drawn with UI Toolkit into the square texture that
    /// <see cref="HeadUpDisplay"/> projects at infinity in front of the plane.
    ///
    /// The texture is a window of the sky around the nose: its centre is straight ahead and a
    /// direction that is a degrees right and b degrees up of the nose lands where it would on a
    /// screen far ahead (tan a, tan b). Symbols drawn this way lie on what they mark: the horizon
    /// line on the horizon, the flight path marker where the plane is going, the box on the target.
    /// The speed, altitude, heading and weapon readouts are fixed on the glass, like on a real HUD.
    ///
    /// Every size is in degrees of the pilot's view, so the symbols look the same whatever the size
    /// of the texture. Everything is drawn white; the projection gives it the HUD's green.
    /// </summary>
    public class HudSymbology : VisualElement
    {
        private const float LineDegrees = 0.15f;
        private const float DashDegrees = 0.55f;
        private const float GapDegrees = 0.4f;

        /// <summary>Rungs of the pitch ladder, every this many degrees.</summary>
        private const int RungStep = 5;

        /// <summary>Degrees of view for each degree of heading on the heading tape.</summary>
        private const float TapeScale = 0.4f;

        /// <summary>Degrees of heading shown either side of the middle of the tape.</summary>
        private const float TapeHalfSpan = 18f;

        // Where the readouts sit on the glass, in degrees right of and above the nose.
        private static readonly Vector2 SpeedBoxPlace = new Vector2(-12f, -1.5f);
        private static readonly Vector2 AltitudeBoxPlace = new Vector2(12f, -1.5f);
        private static readonly Vector2 BoxSize = new Vector2(4.8f, 2f);
        private static readonly Vector2 WeaponsPlace = new Vector2(-16f, -7.5f);
        private static readonly Vector2 WarningPlace = new Vector2(0f, -7f);
        private const float HeadingTapeHeight = -12.5f;

        // Room kept free of the pitch ladder around the heading tape, in degrees from its middle.
        private const float TapeAreaHalfWidth = TapeHalfSpan * TapeScale + 1f;
        private const float TapeAreaAbove = 2.3f;
        private const float TapeAreaBelow = 0.9f;

        private static readonly string[] RungNumbers = BuildNumbers(90, n => n.ToString());
        private static readonly string[] HeadingNumbers = BuildNumbers(35, n => n.ToString("00"));

        private readonly float size;

        /// <summary>Pixels for each unit of tangent: a direction (tan a, tan b) is this times it from the centre.</summary>
        private readonly float pixelsPerTangent;

        /// <summary>Largest tangent the texture shows, at its edges.</summary>
        private readonly float edgeTangent;

        /// <summary>Part of the texture the heading tape takes, where the pitch ladder is not drawn.</summary>
        private readonly Rect tapeArea;

        private readonly List<(Vector2 from, Vector2 to)> lines = new List<(Vector2, Vector2)>();
        private readonly List<(Vector2 from, Vector2 to)> dashedLines = new List<(Vector2, Vector2)>();
        private readonly List<(Vector2 centre, float radius)> circles = new List<(Vector2, float)>();

        private readonly List<Label> rungLabels = new List<Label>();
        private readonly List<Label> headingLabels = new List<Label>();
        private readonly Label speedLabel;
        private readonly Label altitudeLabel;
        private readonly Label leftColumn;
        private readonly Label rightColumn;
        private readonly Label weaponsLabel;
        private readonly Label warningLabel;
        private readonly Label targetLabel;

        private int rungLabelsUsed;
        private int headingLabelsUsed;

        /// <param name="size">Width and height of the texture, in UI pixels.</param>
        /// <param name="halfFieldOfView">Degrees from the centre to an edge of the texture.</param>
        public HudSymbology(float size, float halfFieldOfView)
        {
            this.size = size;
            edgeTangent = Mathf.Tan(halfFieldOfView * Mathf.Deg2Rad);
            pixelsPerTangent = size * 0.5f / edgeTangent;

            Vector2 tape = Degrees(0f, HeadingTapeHeight);
            tapeArea = Rect.MinMaxRect(
                tape.x - Pixels(TapeAreaHalfWidth), tape.y - Pixels(TapeAreaAbove),
                tape.x + Pixels(TapeAreaHalfWidth), tape.y + Pixels(TapeAreaBelow));

            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0f;
            style.top = 0f;
            style.width = size;
            style.height = size;

            for (int i = 0; i < 24; i++)
            {
                rungLabels.Add(AddLabel(1.1f, 3f, TextAnchor.MiddleCenter));
            }

            for (int i = 0; i < 6; i++)
            {
                headingLabels.Add(AddLabel(1.1f, 2.5f, TextAnchor.MiddleCenter));
            }

            speedLabel = AddLabel(1.5f, BoxSize.x, TextAnchor.MiddleCenter);
            altitudeLabel = AddLabel(1.5f, BoxSize.x, TextAnchor.MiddleCenter);
            leftColumn = AddLabel(1.2f, 6f, TextAnchor.UpperLeft, 3);
            rightColumn = AddLabel(1.2f, 6f, TextAnchor.UpperRight, 3);
            weaponsLabel = AddLabel(1.2f, 7f, TextAnchor.UpperLeft, 3);
            warningLabel = AddLabel(1.8f, 12f, TextAnchor.MiddleCenter);
            targetLabel = AddLabel(1.1f, 5f, TextAnchor.MiddleCenter);

            generateVisualContent += Draw;
        }

        /// <summary>Lays the symbols out for <paramref name="data"/> and redraws them.</summary>
        public void Refresh(in HudData data)
        {
            lines.Clear();
            dashedLines.Clear();
            circles.Clear();
            rungLabelsUsed = 0;
            headingLabelsUsed = 0;

            Quaternion toPlane = Quaternion.Inverse(data.Attitude);

            GunCross();
            FlightPathMarker(data, toPlane);
            PitchLadder(data, toPlane);
            HeadingTape(data.Heading);
            Readouts(data);
            Warning(data);
            Target(data);

            HideUnused(rungLabels, rungLabelsUsed);
            HideUnused(headingLabels, headingLabelsUsed);
            MarkDirtyRepaint();
        }

        // ---- Symbols -----------------------------------------------------------------------

        /// <summary>The cross where the guns point, straight ahead of the nose.</summary>
        private void GunCross()
        {
            Vector2 centre = Degrees(0f, 0f);
            float gap = Pixels(0.35f);
            float length = Pixels(0.9f);
            lines.Add((centre + new Vector2(-gap - length, 0f), centre + new Vector2(-gap, 0f)));
            lines.Add((centre + new Vector2(gap, 0f), centre + new Vector2(gap + length, 0f)));
            lines.Add((centre + new Vector2(0f, -gap - length), centre + new Vector2(0f, -gap)));
        }

        /// <summary>
        /// The flight path marker: a circle with wings and a tail where the plane is really going,
        /// below the nose while it flies with angle of attack and to the side in a skid. Held near
        /// the edge of the texture when that is off it.
        /// </summary>
        private void FlightPathMarker(in HudData data, Quaternion toPlane)
        {
            Vector3 velocity = toPlane * data.Velocity;
            Vector2 tangent = Vector2.zero;
            if (velocity.sqrMagnitude > 25f && velocity.z > 0.1f)
            {
                float limit = edgeTangent * 0.8f;
                tangent = new Vector2(
                    Mathf.Clamp(velocity.x / velocity.z, -limit, limit),
                    Mathf.Clamp(velocity.y / velocity.z, -limit, limit));
            }

            Vector2 centre = ToPanel(tangent);
            float radius = Pixels(0.6f);
            circles.Add((centre, radius));
            lines.Add((centre + new Vector2(-radius, 0f), centre + new Vector2(-radius * 2.7f, 0f)));
            lines.Add((centre + new Vector2(radius, 0f), centre + new Vector2(radius * 2.7f, 0f)));
            lines.Add((centre + new Vector2(0f, -radius), centre + new Vector2(0f, -radius * 2f)));
        }

        /// <summary>
        /// The pitch ladder: a long horizon line and a rung every 5 degrees above (solid) and below
        /// (dashed) it, numbered, with ticks at the ends pointing to the horizon. Each rung lies on
        /// its real angle above or below the horizon, centred on where the plane is going, so the
        /// ladder turns with the roll and slides with the pitch by itself. It is cut out around the
        /// heading tape, so the two are never drawn over each other.
        /// </summary>
        private void PitchLadder(in HudData data, Quaternion toPlane)
        {
            // Centred on the direction of travel over the ground, or on the nose when too slow.
            Vector3 along = new Vector3(data.Velocity.x, 0f, data.Velocity.z);
            if (along.sqrMagnitude < 25f)
            {
                Vector3 nose = data.Attitude * Vector3.forward;
                along = new Vector3(nose.x, 0f, nose.z);
            }

            if (along.sqrMagnitude < 1e-6f)
            {
                return;
            }

            along.Normalize();
            Vector3 right = new Vector3(along.z, 0f, -along.x);
            float pitch = Mathf.Asin(Mathf.Clamp((data.Attitude * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg;

            for (int rung = -90 + RungStep; rung < 90; rung += RungStep)
            {
                if (Mathf.Abs(rung - pitch) > 35f)
                {
                    continue;
                }

                bool horizon = rung == 0;
                float inner = horizon ? 1.5f : 2f;
                float outer = horizon ? 9f : 7f;
                var target = rung < 0 ? dashedLines : lines;

                if (!RungPoint(rung, -outer, along, right, toPlane, out Vector2 leftOuter)
                    || !RungPoint(rung, -inner, along, right, toPlane, out Vector2 leftInner)
                    || !RungPoint(rung, inner, along, right, toPlane, out Vector2 rightInner)
                    || !RungPoint(rung, outer, along, right, toPlane, out Vector2 rightOuter))
                {
                    continue;
                }

                AddAroundTape(target, leftOuter, leftInner);
                AddAroundTape(target, rightInner, rightOuter);
                if (horizon)
                {
                    continue;
                }

                // An end of the rung behind the heading tape gets no tick or number: they would be
                // left on their own.
                bool leftShown = !tapeArea.Contains(leftOuter);
                bool rightShown = !tapeArea.Contains(rightOuter);

                // Ticks at the ends, towards the horizon.
                float tickRung = rung - Mathf.Sign(rung) * 0.9f;
                if (RungPoint(tickRung, -outer, along, right, toPlane, out Vector2 leftTick)
                    && RungPoint(tickRung, outer, along, right, toPlane, out Vector2 rightTick))
                {
                    if (leftShown)
                    {
                        AddAroundTape(lines, leftOuter, leftTick);
                    }

                    if (rightShown)
                    {
                        AddAroundTape(lines, rightOuter, rightTick);
                    }
                }

                // Numbers beyond both ends, turned with the rung.
                Vector2 slope = rightOuter - leftOuter;
                float angle = Mathf.Atan2(slope.y, slope.x) * Mathf.Rad2Deg;
                string number = RungNumbers[Mathf.Abs(rung)];
                if (leftShown && RungPoint(rung, -outer - 2f, along, right, toPlane, out Vector2 leftNumber))
                {
                    PlaceRungLabel(number, leftNumber, angle);
                }

                if (rightShown && RungPoint(rung, outer + 2f, along, right, toPlane, out Vector2 rightNumber))
                {
                    PlaceRungLabel(number, rightNumber, angle);
                }
            }
        }

        /// <summary>
        /// Where on the texture a point of a rung lands: <paramref name="elevation"/> degrees above
        /// the horizon, <paramref name="offset"/> degrees right of the middle of the rung.
        /// </summary>
        private bool RungPoint(float elevation, float offset, Vector3 along, Vector3 right, Quaternion toPlane, out Vector2 point)
        {
            float radians = elevation * Mathf.Deg2Rad;
            Vector3 middle = along * Mathf.Cos(radians) + Vector3.up * Mathf.Sin(radians);
            Vector3 direction = middle + right * Mathf.Tan(offset * Mathf.Deg2Rad);
            return Project(toPlane * direction, out point);
        }

        /// <summary>Adds the parts of a line of the ladder that are outside the heading tape's area.</summary>
        private void AddAroundTape(List<(Vector2 from, Vector2 to)> target, Vector2 from, Vector2 to)
        {
            // The stretch of the line inside the area, as fractions of its length: it is inside
            // where it is between the two sides and between the top and the bottom at once.
            Vector2 step = to - from;
            float enter = 0f;
            float exit = 1f;
            if (!ClipToSpan(from.x, step.x, tapeArea.xMin, tapeArea.xMax, ref enter, ref exit)
                || !ClipToSpan(from.y, step.y, tapeArea.yMin, tapeArea.yMax, ref enter, ref exit))
            {
                target.Add((from, to));
                return;
            }

            if (enter > 0f)
            {
                target.Add((from, from + step * enter));
            }

            if (exit < 1f)
            {
                target.Add((from + step * exit, to));
            }
        }

        /// <summary>
        /// Narrows <paramref name="enter"/>..<paramref name="exit"/> to where a line is between
        /// <paramref name="min"/> and <paramref name="max"/> on one axis; false if it never is.
        /// </summary>
        private static bool ClipToSpan(float start, float step, float min, float max, ref float enter, ref float exit)
        {
            if (Mathf.Abs(step) < 1e-4f)
            {
                return start > min && start < max;
            }

            float a = (min - start) / step;
            float b = (max - start) / step;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            exit = Mathf.Min(exit, Mathf.Max(a, b));
            return enter < exit;
        }

        private void PlaceRungLabel(string text, Vector2 centre, float angle)
        {
            if (rungLabelsUsed >= rungLabels.Count || !IsInside(centre, 1f))
            {
                return;
            }

            // The number is about this far across from its centre, whichever way it is turned.
            float reach = Pixels(0.7f);
            if (centre.x > tapeArea.xMin - reach && centre.x < tapeArea.xMax + reach
                && centre.y > tapeArea.yMin - reach && centre.y < tapeArea.yMax + reach)
            {
                return;
            }

            Label label = rungLabels[rungLabelsUsed++];
            SetText(label, text);
            Place(label, centre);
            label.style.rotate = new Rotate(Angle.Degrees(angle));
        }

        /// <summary>The heading tape at the bottom of the glass, with a caret under the heading.</summary>
        private void HeadingTape(float heading)
        {
            Vector2 middle = Degrees(0f, HeadingTapeHeight);
            float pixelsPerHeading = Pixels(TapeScale);
            int first = Mathf.CeilToInt((heading - TapeHalfSpan) / 5f) * 5;
            for (int mark = first; mark <= heading + TapeHalfSpan; mark += 5)
            {
                float x = middle.x + (mark - heading) * pixelsPerHeading;
                bool major = mark % 10 == 0;
                float tick = Pixels(major ? 0.6f : 0.35f);
                lines.Add((new Vector2(x, middle.y), new Vector2(x, middle.y - tick)));

                if (major && headingLabelsUsed < headingLabels.Count)
                {
                    int wrapped = ((mark % 360) + 360) % 360;
                    Label label = headingLabels[headingLabelsUsed++];
                    SetText(label, HeadingNumbers[wrapped / 10]);
                    Place(label, new Vector2(x, middle.y - Pixels(1.4f)));
                    label.style.rotate = new Rotate(Angle.Degrees(0f));
                }
            }

            float halfTape = TapeHalfSpan * pixelsPerHeading;
            lines.Add((new Vector2(middle.x - halfTape, middle.y), new Vector2(middle.x + halfTape, middle.y)));
            float caret = Pixels(0.4f);
            lines.Add((middle + new Vector2(0f, Pixels(0.15f)), middle + new Vector2(-caret, caret * 1.6f)));
            lines.Add((middle + new Vector2(0f, Pixels(0.15f)), middle + new Vector2(caret, caret * 1.6f)));
        }

        /// <summary>
        /// Speed (km/h) in a box on the left and altitude (m) in a box on the right, with the g,
        /// Mach and angle of attack under the speed, the throttle under the altitude and the weapons
        /// at the bottom left.
        /// </summary>
        private void Readouts(in HudData data)
        {
            Vector2 boxPixels = new Vector2(Pixels(BoxSize.x), Pixels(BoxSize.y));
            Vector2 speedBox = Degrees(SpeedBoxPlace.x, SpeedBoxPlace.y);
            Vector2 altitudeBox = Degrees(AltitudeBoxPlace.x, AltitudeBoxPlace.y);
            Box(speedBox, boxPixels);
            Box(altitudeBox, boxPixels);

            SetText(speedLabel, Mathf.RoundToInt(data.SpeedKmh).ToString());
            Place(speedLabel, speedBox);
            SetText(altitudeLabel, Mathf.RoundToInt(data.Altitude).ToString());
            Place(altitudeLabel, altitudeBox);

            float below = boxPixels.y * 0.5f + Pixels(0.5f);
            SetText(leftColumn, string.Format(CultureInfo.InvariantCulture, "G {0:0.0}\nM {1:0.00}\nα {2}", data.LoadFactor, data.Mach, Mathf.RoundToInt(data.AngleOfAttack)));
            PlaceTopLeft(leftColumn, speedBox + new Vector2(-boxPixels.x * 0.5f, below));

            SetText(rightColumn, $"THR {Mathf.RoundToInt(data.Throttle * 100f)}");
            PlaceTopLeft(rightColumn, altitudeBox + new Vector2(boxPixels.x * 0.5f - Width(rightColumn), below));

            string missiles = data.HasMissiles ? $"MSL {data.Missiles}" : "MSL -";
            string flares = data.HasFlares ? $"FLR {data.Flares}" : "FLR -";
            string gun = !data.HasGun ? "GUN -" : data.GunOverheated ? "GUN OVHT" : data.GunHeat >= 0.75f ? "GUN HOT" : "GUN";
            SetText(weaponsLabel, $"{missiles}\n{flares}\n{gun}");
            PlaceTopLeft(weaponsLabel, Degrees(WeaponsPlace.x, WeaponsPlace.y));
        }

        /// <summary>The most urgent warning, under the gun cross: MISSILE and STALL flash.</summary>
        private void Warning(in HudData data)
        {
            bool flashOn = Mathf.Repeat(Time.unscaledTime * 4f, 1f) < 0.5f;
            string text = data.MissileIncoming ? (flashOn ? "MISSILE" : "")
                : data.LockedOnto ? "LOCKED"
                : data.BeingLocked ? "LOCK"
                : data.Stalled ? (flashOn ? "STALL" : "")
                : data.GunOverheated ? "OVERHEAT"
                : "";
            SetText(warningLabel, text);
            Place(warningLabel, Degrees(WarningPlace.x, WarningPlace.y));
        }

        /// <summary>
        /// The target box on the plane being locked, closing in while the lock builds, with a
        /// diamond in it once locked and the range under it in km. When the target is off the
        /// texture, a line from the gun cross points to it, with how many degrees away it is.
        /// </summary>
        private void Target(in HudData data)
        {
            targetLabel.style.display = data.HasTarget ? DisplayStyle.Flex : DisplayStyle.None;
            if (!data.HasTarget)
            {
                return;
            }

            Vector3 direction = data.TargetDirection;
            if (Project(direction, out Vector2 point) && IsInside(point, 0.85f))
            {
                float half = Pixels(Mathf.Lerp(2f, 1f, data.LockProgress));
                Box(point, new Vector2(half * 2f, half * 2f));
                if (data.TargetLocked)
                {
                    float diamond = half * 0.55f;
                    lines.Add((point + new Vector2(0f, -diamond), point + new Vector2(diamond, 0f)));
                    lines.Add((point + new Vector2(diamond, 0f), point + new Vector2(0f, diamond)));
                    lines.Add((point + new Vector2(0f, diamond), point + new Vector2(-diamond, 0f)));
                    lines.Add((point + new Vector2(-diamond, 0f), point + new Vector2(0f, -diamond)));
                }

                SetText(targetLabel, (data.TargetDistance / 1000f).ToString("0.0", CultureInfo.InvariantCulture));
                Place(targetLabel, point + new Vector2(0f, half + Pixels(1f)));
                return;
            }

            // Off the texture: the target locator line, from the gun cross towards the target.
            var across = new Vector2(direction.x, -direction.y);
            if (across.sqrMagnitude < 1e-6f)
            {
                across = Vector2.up;
            }

            across.Normalize();
            Vector2 centre = Degrees(0f, 0f);
            Vector2 start = centre + across * Pixels(1.5f);
            Vector2 end = centre + across * Pixels(6f);
            var side = new Vector2(-across.y, across.x);
            float head = Pixels(0.5f);
            lines.Add((start, end));
            lines.Add((end, end - across * head + side * head * 0.6f));
            lines.Add((end, end - across * head - side * head * 0.6f));

            float offBoresight = Vector3.Angle(Vector3.forward, direction);
            SetText(targetLabel, Mathf.RoundToInt(offBoresight).ToString());
            Place(targetLabel, end + across * Pixels(1.3f));
        }

        // ---- Drawing -----------------------------------------------------------------------

        private void Draw(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            painter.strokeColor = Color.white;
            painter.lineWidth = Pixels(LineDegrees);
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;

            painter.BeginPath();
            foreach ((Vector2 from, Vector2 to) in lines)
            {
                painter.MoveTo(from);
                painter.LineTo(to);
            }

            float dash = Pixels(DashDegrees);
            float gap = Pixels(GapDegrees);
            foreach ((Vector2 from, Vector2 to) in dashedLines)
            {
                Vector2 step = to - from;
                float length = step.magnitude;
                if (length < 0.01f)
                {
                    continue;
                }

                step /= length;
                for (float start = 0f; start < length; start += dash + gap)
                {
                    painter.MoveTo(from + step * start);
                    painter.LineTo(from + step * Mathf.Min(start + dash, length));
                }
            }

            painter.Stroke();

            foreach ((Vector2 centre, float radius) in circles)
            {
                painter.BeginPath();
                painter.Arc(centre, radius, Angle.Degrees(0f), Angle.Degrees(360f));
                painter.ClosePath();
                painter.Stroke();
            }
        }

        private void Box(Vector2 centre, Vector2 boxSize)
        {
            Vector2 half = boxSize * 0.5f;
            Vector2 topLeft = centre - half;
            Vector2 bottomRight = centre + half;
            var topRight = new Vector2(bottomRight.x, topLeft.y);
            var bottomLeft = new Vector2(topLeft.x, bottomRight.y);
            lines.Add((topLeft, topRight));
            lines.Add((topRight, bottomRight));
            lines.Add((bottomRight, bottomLeft));
            lines.Add((bottomLeft, topLeft));
        }

        // ---- Geometry ----------------------------------------------------------------------

        /// <summary>Texture point of a direction <paramref name="right"/> degrees right of and <paramref name="up"/> degrees above the nose.</summary>
        private Vector2 Degrees(float right, float up)
        {
            return ToPanel(new Vector2(Mathf.Tan(right * Mathf.Deg2Rad), Mathf.Tan(up * Mathf.Deg2Rad)));
        }

        /// <summary>Pixels a small angle spans near the centre of the texture.</summary>
        private float Pixels(float degrees)
        {
            return Mathf.Tan(degrees * Mathf.Deg2Rad) * pixelsPerTangent;
        }

        private Vector2 ToPanel(Vector2 tangent)
        {
            return new Vector2(size * 0.5f + tangent.x * pixelsPerTangent, size * 0.5f - tangent.y * pixelsPerTangent);
        }

        /// <summary>Texture point of a direction in the plane's axes; false if it is not ahead.</summary>
        private bool Project(Vector3 direction, out Vector2 point)
        {
            if (direction.z <= 0.05f * direction.magnitude)
            {
                point = default;
                return false;
            }

            point = ToPanel(new Vector2(direction.x / direction.z, direction.y / direction.z));
            return true;
        }

        /// <summary>True if <paramref name="point"/> is within <paramref name="fraction"/> of the half size from the centre.</summary>
        private bool IsInside(Vector2 point, float fraction)
        {
            float half = size * 0.5f * fraction;
            return Mathf.Abs(point.x - size * 0.5f) <= half && Mathf.Abs(point.y - size * 0.5f) <= half;
        }

        // ---- Labels ------------------------------------------------------------------------

        /// <summary>A label <paramref name="fontDegrees"/> tall and <paramref name="widthDegrees"/> wide.</summary>
        private Label AddLabel(float fontDegrees, float widthDegrees, TextAnchor anchor, int lineCount = 1)
        {
            float fontSize = Pixels(fontDegrees);
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.width = Pixels(widthDegrees);
            label.style.height = fontSize * 1.25f * lineCount;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0f;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0f;
            label.style.fontSize = fontSize;
            label.style.color = Color.white;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.unityTextAlign = anchor;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            Add(label);
            return label;
        }

        private static void SetText(Label label, string text)
        {
            if (label.text != text)
            {
                label.text = text;
            }

            label.style.display = DisplayStyle.Flex;
        }

        private static float Width(Label label)
        {
            return label.style.width.value.value;
        }

        /// <summary>Centres a label on a point.</summary>
        private static void Place(Label label, Vector2 centre)
        {
            label.style.left = centre.x - Width(label) * 0.5f;
            label.style.top = centre.y - label.style.height.value.value * 0.5f;
        }

        private static void PlaceTopLeft(Label label, Vector2 corner)
        {
            label.style.left = corner.x;
            label.style.top = corner.y;
        }

        private static void HideUnused(List<Label> labels, int used)
        {
            for (int i = used; i < labels.Count; i++)
            {
                labels[i].style.display = DisplayStyle.None;
            }
        }

        private static string[] BuildNumbers(int last, System.Func<int, string> format)
        {
            var numbers = new string[last + 1];
            for (int i = 0; i <= last; i++)
            {
                numbers[i] = format(i);
            }

            return numbers;
        }
    }
}
