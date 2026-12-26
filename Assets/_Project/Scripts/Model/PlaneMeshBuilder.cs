using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Model
{
    /// <summary>Paint of each part of the plane, turned into a material slot in Unity.</summary>
    public enum PlanePaint
    {
        Body,
        Radome,
        Glass,
        Metal,
        Dark,
        Missile,
    }

    /// <summary>
    /// One piece of the plane built by <see cref="PlaneMeshBuilder"/>: vertices relative to
    /// <see cref="Pivot"/> (the hinge of a control surface, or the plane's origin for the rest).
    /// </summary>
    public sealed class MeshPart
    {
        public MeshPart(string name, PlanePaint paint, Vector3 pivot)
        {
            Name = name;
            Paint = paint;
            Pivot = pivot;
        }

        public string Name { get; }
        public PlanePaint Paint { get; }
        public Vector3 Pivot { get; }
        public List<Vector3> Vertices { get; } = new List<Vector3>();
        public List<Vector3> Normals { get; } = new List<Vector3>();
        public List<int> Triangles { get; } = new List<int>();
    }

    /// <summary>
    /// Builds a jet fighter out of lofted cross-sections and airfoils, in the plane's own axes
    /// (x right, y up, z forward, in metres). It fits the colliders and hinges the plane already
    /// has: an 8 m body, a 10 m span, ailerons hinged at x = ±3.7, z = -0.5, the elevator at
    /// y = 0.2, z = -4, the rudder at y = 1.4, z = -4 and the air brake at y = 0.59, z = 0.5.
    /// </summary>
    public static class PlaneMeshBuilder
    {
        // Fuselage keys from the tail to the nose: z, half width, height above and depth below
        // the centre line, centre line height, and how square the section is (2 = ellipse).
        private static readonly float[,] FuselageKeys =
        {
            //   z     width  top    bottom centre square
            { -4.05f, 0.44f, 0.44f, 0.44f, 0.00f, 2.0f },
            { -3.70f, 0.50f, 0.50f, 0.47f, 0.00f, 2.2f },
            { -2.60f, 0.60f, 0.62f, 0.50f, 0.00f, 2.9f },
            { -1.00f, 0.66f, 0.62f, 0.56f, 0.00f, 3.1f },
            {  0.50f, 0.66f, 0.58f, 0.62f, 0.00f, 3.1f },
            {  1.60f, 0.58f, 0.52f, 0.60f, 0.00f, 2.9f },
            {  2.70f, 0.48f, 0.46f, 0.48f, -0.01f, 2.5f },
            {  3.60f, 0.38f, 0.36f, 0.36f, -0.03f, 2.2f },
            {  4.30f, 0.24f, 0.22f, 0.22f, -0.05f, 2.0f },
            {  4.75f, 0.11f, 0.10f, 0.10f, -0.06f, 2.0f },
            {  5.00f, 0.03f, 0.03f, 0.03f, -0.07f, 2.0f },
            {  5.04f, 0.00f, 0.00f, 0.00f, -0.07f, 2.0f },
        };

        private const float RadomeStart = 4.1f;

        /// <summary>
        /// Where the pilot's eyes are, in the plane's axes: inside the canopy, high enough to see
        /// over the nose. The cockpit and its camera are placed around this point.
        /// </summary>
        public static readonly Vector3 EyePosition = new Vector3(0f, 0.92f, 2.2f);

        private const float AirBrakeHalfWidth = 0.36f;
        private const float AirBrakeLength = 1.5f;
        private const float CanopyHalfWidth = 0.42f;
        private const float CanopyHeight = 0.8f;
        private const int Around = 40;

        private static readonly Vector3 Back = new Vector3(0f, 0f, -1f);

        /// <summary>Builds every part of the fighter.</summary>
        public static List<MeshPart> Build()
        {
            var parts = new List<MeshPart>();

            MeshPart body = Add(parts, "Fuselage", PlanePaint.Body, Vector3.zero);
            Fuselage(body, -4.05f, RadomeStart);
            Intake(body, Add(parts, "Fuselage", PlanePaint.Dark, Vector3.zero));
            Fuselage(Add(parts, "Fuselage", PlanePaint.Radome, Vector3.zero), RadomeStart, 5.04f);
            Canopy(Add(parts, "Fuselage", PlanePaint.Glass, Vector3.zero), Add(parts, "Fuselage", PlanePaint.Metal, Vector3.zero));
            Nozzle(Add(parts, "Fuselage", PlanePaint.Metal, Vector3.zero), Add(parts, "Fuselage", PlanePaint.Dark, Vector3.zero));

            MeshPart wings = Add(parts, "Wings", PlanePaint.Body, Vector3.zero);
            MeshPart missiles = Add(parts, "Wings", PlanePaint.Missile, Vector3.zero);
            MeshPart missileTips = Add(parts, "Wings", PlanePaint.Dark, Vector3.zero);
            foreach (float side in new[] { -1f, 1f })
            {
                Wing(wings, side);
                Strake(wings, side);
                WingtipMissile(missiles, missileTips, wings, side);
                VentralFin(body, side);
            }

            Fin(Add(parts, "Tail", PlanePaint.Body, Vector3.zero));
            MeshPart stabilizer = Add(parts, "Stabilizer", PlanePaint.Body, Vector3.zero);
            foreach (float side in new[] { -1f, 1f })
            {
                Stabilizer(stabilizer, side);
            }

            Aileron(Add(parts, "LeftAileron", PlanePaint.Body, new Vector3(-3.7f, 0f, -0.5f)), -1f);
            Aileron(Add(parts, "RightAileron", PlanePaint.Body, new Vector3(3.7f, 0f, -0.5f)), 1f);
            Elevator(Add(parts, "Elevator", PlanePaint.Body, new Vector3(0f, 0.2f, -4f)));
            Rudder(Add(parts, "Rudder", PlanePaint.Body, new Vector3(0f, 1.4f, -4f)));

            var brakeHinge = new Vector3(0f, 0.59f, 0.5f);
            AirBrake(Add(parts, "AirBrake", PlanePaint.Body, brakeHinge), Add(parts, "AirBrake", PlanePaint.Metal, brakeHinge), brakeHinge);
            AirBrakeWell(Add(parts, "Fuselage", PlanePaint.Dark, Vector3.zero), brakeHinge);
            return parts;
        }

        private static MeshPart Add(List<MeshPart> parts, string name, PlanePaint paint, Vector3 pivot)
        {
            var part = new MeshPart(name, paint, pivot);
            parts.Add(part);
            return part;
        }

        // ---------------------------------------------------------------- fuselage

        private static void Fuselage(MeshPart part, float from, float to)
        {
            var rings = new List<Vector3[]>();
            int steps = Mathf.CeilToInt((to - from) / 0.08f);
            for (int i = 0; i <= steps; i++)
            {
                rings.Add(FuselageRing(Mathf.Lerp(from, to, i / (float)steps)));
            }

            Loft(part, rings, true);
            if (from <= -4f)
            {
                // The end of the body is hidden by the nozzle, but close it anyway.
                Cap(part, rings[0], Back);
            }
        }

        private static Vector3[] FuselageRing(float z)
        {
            float width = Key(z, 1);
            float top = Key(z, 2);
            float bottom = Key(z, 3);
            float centre = Key(z, 4);
            float square = Key(z, 5);
            var ring = new Vector3[Around];
            for (int i = 0; i < Around; i++)
            {
                float angle = i * Mathf.PI * 2f / Around;
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);
                float x = width * Superellipse(c, square);
                float y = centre + (s >= 0f ? top : bottom) * Superellipse(s, square);
                ring[i] = new Vector3(x, y, z);
            }

            return ring;
        }

        /// <summary>Height of the top of the body at <paramref name="z"/>, for what sits on it.</summary>
        private static float FuselageTop(float z) => Key(z, 4) + Key(z, 2);

        private static float FuselageBottom(float z) => Key(z, 4) - Key(z, 3);

        /// <summary>Height of the upper side of the body at <paramref name="z"/>, <paramref name="x"/> metres off its middle.</summary>
        private static float FuselageTop(float x, float z)
        {
            float square = Key(z, 5);
            float across = Mathf.Clamp01(Mathf.Abs(x) / Key(z, 1));
            return Key(z, 4) + Key(z, 2) * Mathf.Pow(1f - Mathf.Pow(across, square), 1f / square);
        }

        /// <summary>Smooth curve (cubic Hermite) through one column of <see cref="FuselageKeys"/>.</summary>
        private static float Key(float z, int column)
        {
            int count = FuselageKeys.GetLength(0);
            if (z <= FuselageKeys[0, 0])
            {
                return FuselageKeys[0, column];
            }

            if (z >= FuselageKeys[count - 1, 0])
            {
                return FuselageKeys[count - 1, column];
            }

            int k = 0;
            while (FuselageKeys[k + 1, 0] < z)
            {
                k++;
            }

            float z0 = FuselageKeys[k, 0];
            float z1 = FuselageKeys[k + 1, 0];
            float v0 = FuselageKeys[k, column];
            float v1 = FuselageKeys[k + 1, column];
            float m0 = Slope(k, column) * (z1 - z0);
            float m1 = Slope(k + 1, column) * (z1 - z0);
            float t = (z - z0) / (z1 - z0);
            float t2 = t * t;
            float t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * v0 + (t3 - 2f * t2 + t) * m0 + (-2f * t3 + 3f * t2) * v1 + (t3 - t2) * m1;
        }

        private static float Slope(int k, int column)
        {
            int count = FuselageKeys.GetLength(0);
            int a = Mathf.Max(0, k - 1);
            int b = Mathf.Min(count - 1, k + 1);
            float slope = (FuselageKeys[b, column] - FuselageKeys[a, column]) / (FuselageKeys[b, 0] - FuselageKeys[a, 0]);

            // Flat at a local top or bottom, so the curve does not overshoot between keys.
            float before = FuselageKeys[k, column] - FuselageKeys[a, column];
            float after = FuselageKeys[b, column] - FuselageKeys[k, column];
            return before * after <= 0f && k > 0 && k < count - 1 ? 0f : slope;
        }

        private static float Superellipse(float value, float square)
        {
            return Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), 2f / square);
        }

        private static void Canopy(MeshPart part, MeshPart frame)
        {
            const float back = 0.75f;
            const float front = 3.55f;
            var rings = new List<Vector3[]>();
            const int steps = 40;
            const int across = 28;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float z = Mathf.Lerp(back, front, u);

                // A teardrop: blunt in front of the pilot, long and slender behind.
                float shape = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.9f)), 0.75f);
                float halfWidth = CanopyHalfWidth * shape;
                float height = CanopyHeight * Mathf.Pow(shape, 1.25f);
                float baseY = FuselageTop(z) - 0.1f;
                var ring = new Vector3[across + 1];
                for (int j = 0; j <= across; j++)
                {
                    float angle = Mathf.Lerp(-0.25f, Mathf.PI + 0.25f, j / (float)across);
                    float c = Mathf.Cos(angle);
                    float s = Mathf.Sin(angle);
                    ring[j] = new Vector3(halfWidth * Superellipse(c, 2.3f), baseY + height * Mathf.Max(s, -0.3f), z);
                }

                rings.Add(ring);
            }

            Loft(part, rings, false);

            // The windscreen bow: a thin frame across the glass in front of the pilot.
            int bow = Mathf.RoundToInt(steps * 0.9f);
            var frameRings = new List<Vector3[]>();
            foreach (float grow in new[] { 1.0f, 1.035f, 1.035f, 1.0f })
            {
                var ring = new Vector3[across + 1];
                float baseY = FuselageTop(rings[bow][0].z) - 0.1f;
                for (int j = 0; j <= across; j++)
                {
                    Vector3 p = rings[bow][j];
                    ring[j] = new Vector3(p.x * grow, baseY + (p.y - baseY) * grow, p.z);
                }

                frameRings.Add(ring);
            }

            for (int i = 0; i < frameRings.Count; i++)
            {
                for (int j = 0; j <= across; j++)
                {
                    frameRings[i][j].z += (i - 1.5f) * 0.035f;
                }
            }

            // Seen from the cockpit too, so it is built facing both ways.
            Loft(frame, frameRings, false);
            Loft(frame, frameRings, false, null, true);
        }

        /// <summary>The air intake under the belly: a rounded duct whose dark mouth faces forward.</summary>
        private static void Intake(MeshPart outside, MeshPart inside)
        {
            const float mouth = 1.85f;
            var rings = new List<Vector3[]>();
            const int steps = 30;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float z = Mathf.Lerp(-1.4f, mouth, u);

                // It grows out of the belly behind and is full size from the wing forward.
                float grow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.4f, 0.4f, z));
                float halfWidth = Mathf.Lerp(0.22f, 0.42f, grow);
                float halfHeight = Mathf.Lerp(0.08f, 0.27f, grow);
                float centre = FuselageBottom(z) + Mathf.Lerp(0.12f, -0.12f, grow);
                rings.Add(RoundedRect(halfWidth, halfHeight, centre, z, 0.6f));
            }

            Loft(outside, rings, true);

            // The dark mouth, a little inside the lip.
            Vector3[] lip = RoundedRect(0.36f, 0.21f, FuselageBottom(mouth) - 0.12f, mouth - 0.02f, 0.6f);
            Cap(inside, lip, Vector3.forward);
        }

        private static Vector3[] RoundedRect(float halfWidth, float halfHeight, float centreY, float z, float roundness)
        {
            var ring = new Vector3[Around];
            for (int i = 0; i < Around; i++)
            {
                float angle = i * Mathf.PI * 2f / Around;
                float square = Mathf.Lerp(6f, 2f, roundness);
                ring[i] = new Vector3(halfWidth * Superellipse(Mathf.Cos(angle), square),
                                      centreY + halfHeight * Superellipse(Mathf.Sin(angle), square), z);
            }

            return ring;
        }

        private static void Nozzle(MeshPart metal, MeshPart dark)
        {
            // Outer petals narrowing towards the back, a lip, and the dark inside of the jet pipe.
            var outer = new List<Vector3[]>
            {
                Circle(0.47f, 0f, -3.9f),
                Circle(0.46f, 0f, -4.1f),
                Circle(0.42f, 0f, -4.4f),
                Circle(0.40f, 0f, -4.5f),
            };
            Loft(metal, outer, true);

            var lip = new List<Vector3[]> { Circle(0.40f, 0f, -4.5f), Circle(0.34f, 0f, -4.5f) };
            Loft(metal, lip, true, Back);

            var pipe = new List<Vector3[]> { Circle(0.34f, 0f, -4.5f), Circle(0.36f, 0f, -4.0f) };
            Loft(dark, pipe, true, null, true);
            Cap(dark, Circle(0.36f, 0f, -4.0f), Back);
        }

        private static Vector3[] Circle(float radius, float y, float z)
        {
            var ring = new Vector3[Around];
            for (int i = 0; i < Around; i++)
            {
                float angle = i * Mathf.PI * 2f / Around;
                ring[i] = new Vector3(radius * Mathf.Cos(angle), y + radius * Mathf.Sin(angle), z);
            }

            return ring;
        }

        // ---------------------------------------------------------------- flying surfaces

        private static void Wing(MeshPart part, float side)
        {
            // Leading edge swept back from the body to the tip; the trailing edge is straight
            // across at z = -1, with the ailerons hinged at z = -0.5 between x = 2.6 and 4.8.
            Vector3 rootLe = new Vector3(0.5f * side, 0f, 2.75f);
            Vector3 tipLe = new Vector3(5.0f * side, 0f, 0.05f);
            float rootChord = 3.75f;
            float tipChord = 1.05f;
            const float thickness = 0.05f;

            Panel(part, rootLe, rootChord, tipLe, tipChord, side, 0.5f, 2.6f, 0f, 1f, thickness, false, false);
            Panel(part, rootLe, rootChord, tipLe, tipChord, side, 2.6f, 4.8f, 0f, HingeFraction, thickness, false, false);
            Panel(part, rootLe, rootChord, tipLe, tipChord, side, 4.8f, 5.0f, 0f, 1f, thickness, false, true);
        }

        /// <summary>The part of the wing chord in front of the aileron hinge (z = -0.5).</summary>
        private static float HingeFraction(float leZ, float chord) => (leZ + 0.5f) / chord;

        /// <summary>
        /// One spanwise slice of a trapezoid wing between <paramref name="x0"/> and <paramref name="x1"/>
        /// (distances from the centre line), from fraction <paramref name="f0"/> of the chord to
        /// <paramref name="f1"/> (a function, so it can stop at a hinge line).
        /// </summary>
        private static void Panel(MeshPart part, Vector3 rootLe, float rootChord, Vector3 tipLe, float tipChord, float side,
                                  float x0, float x1, float f0, Func<float, float, float> f1, float thickness,
                                  bool capRoot, bool capTip)
        {
            float span = Mathf.Abs(tipLe.x - rootLe.x);
            Vector3 le0 = Vector3.Lerp(rootLe, tipLe, (x0 - Mathf.Abs(rootLe.x)) / span);
            Vector3 le1 = Vector3.Lerp(rootLe, tipLe, (x1 - Mathf.Abs(rootLe.x)) / span);
            float c0 = Mathf.Lerp(rootChord, tipChord, (x0 - Mathf.Abs(rootLe.x)) / span);
            float c1 = Mathf.Lerp(rootChord, tipChord, (x1 - Mathf.Abs(rootLe.x)) / span);
            Surface(part, le0, c0, f0, f1(le0.z, c0), le1, c1, f0, f1(le1.z, c1), Back, Vector3.up,
                    new Vector3(side, 0f, 0f), thickness, capRoot, capTip);
        }

        private static void Panel(MeshPart part, Vector3 rootLe, float rootChord, Vector3 tipLe, float tipChord, float side,
                                  float x0, float x1, float f0, float f1, float thickness, bool capRoot, bool capTip)
        {
            Panel(part, rootLe, rootChord, tipLe, tipChord, side, x0, x1, f0, (z, c) => f1, thickness, capRoot, capTip);
        }

        /// <summary>The leading-edge extension: a thin blade running forward from the wing root along the body.</summary>
        private static void Strake(MeshPart part, float side)
        {
            Surface(part, new Vector3(0.34f * side, 0f, 3.85f), 3.15f, 0f, 1f,
                    new Vector3(0.95f * side, 0f, 2.35f), 1.6f, 0f, 1f, Back, Vector3.up,
                    new Vector3(side, 0f, 0f), 0.02f, false, false);
        }

        private static void Aileron(MeshPart part, float side)
        {
            // In the hinge's own axes: from x = -1.1 to 1.1 around the hinge, 0.5 m behind it.
            Surface(part, new Vector3(-1.1f, 0f, 0f), 0.5f, 0f, 1f, new Vector3(1.1f, 0f, 0f), 0.5f, 0f, 1f,
                    Back, Vector3.up, Vector3.right, 0.1f, true, true, true);
        }

        private static void Fin(MeshPart part)
        {
            // Vertical fin. Its airfoil runs on to the back of the rudder (z = -4.5) and is cut at
            // the rudder hinge (z = -4), so the two meet with the same thickness.
            Surface(part, new Vector3(0f, 0.35f, -1.35f), 3.15f, 0f, 2.65f / 3.15f, new Vector3(0f, 2.25f, -3.25f), 1.25f, 0f, 0.75f / 1.25f,
                    Back, Vector3.right, Vector3.up, 0.06f, false, true);
        }

        private static void Rudder(MeshPart part)
        {
            Surface(part, new Vector3(0f, -0.6f, 0f), 0.5f, 0f, 1f, new Vector3(0f, 0.6f, 0f), 0.42f, 0f, 1f,
                    Back, Vector3.right, Vector3.up, 0.08f, true, true, true);
        }

        /// <summary>
        /// The air brake, closed: a panel that follows the back of the body from its hinge, behind the canopy,
        /// towards the fin. Its two sides meet at the edges.
        /// </summary>
        private static void AirBrake(MeshPart outside, MeshPart inside, Vector3 hinge)
        {
            Loft(outside, AirBrakeSheet(hinge, hinge.z, 0.008f, 0.03f, AirBrakeHalfWidth, 0f, AirBrakeLength), false, Vector3.up);
            Loft(inside, AirBrakeSheet(hinge, hinge.z, 0.008f, 0.008f, AirBrakeHalfWidth, 0f, AirBrakeLength), false, Vector3.down);
        }

        /// <summary>The dark hole the panel leaves in the back of the body when it opens.</summary>
        private static void AirBrakeWell(MeshPart part, Vector3 hinge)
        {
            const float rim = 0.05f;
            List<Vector3[]> sheet = AirBrakeSheet(Vector3.zero, hinge.z, 0.004f, 0.004f, AirBrakeHalfWidth - rim, rim, AirBrakeLength - rim);
            Loft(part, sheet, false, Vector3.up);
        }

        /// <summary>
        /// A sheet over the back of the body, <paramref name="edge"/> metres above it at the edges and
        /// <paramref name="middle"/> in the rest, from one distance behind the hinge to another, seen from <paramref name="origin"/>.
        /// </summary>
        private static List<Vector3[]> AirBrakeSheet(Vector3 origin, float hingeZ, float edge, float middle, float halfWidth, float from, float to)
        {
            const int along = 20;
            const int across = 16;
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= along; i++)
            {
                float z = hingeZ - Mathf.Lerp(from, to, i / (float)along);
                var ring = new Vector3[across + 1];
                for (int j = 0; j <= across; j++)
                {
                    float x = Mathf.Lerp(-halfWidth, halfWidth, j / (float)across);
                    bool atEdge = i == 0 || i == along || j == 0 || j == across;
                    ring[j] = new Vector3(x, FuselageTop(x, z) + (atEdge ? edge : middle), z) - origin;
                }

                rings.Add(ring);
            }

            return rings;
        }

        private static void Stabilizer(MeshPart part, float side)
        {
            // The fixed root of the tailplane; the elevator behind it from x = 0.5 to 2.
            Surface(part, new Vector3(0.35f * side, 0.2f, -2.75f), 1.75f, 0f, 1.25f / 1.75f,
                    new Vector3(2.2f * side, 0.2f, -3.55f), 0.95f, 0f, 0.45f / 0.95f,
                    Back, Vector3.up, new Vector3(side, 0f, 0f), 0.05f, false, true);
        }

        private static void Elevator(MeshPart part)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Surface(part, new Vector3(0.52f * side, 0f, 0f), 0.5f, 0f, 1f, new Vector3(2.2f * side, 0f, 0f), 0.38f, 0f, 1f,
                        Back, Vector3.up, new Vector3(side, 0f, 0f), 0.07f, true, true, true);
            }
        }

        private static void VentralFin(MeshPart part, float side)
        {
            // Two small fins under the tail, canted outwards.
            float cant = 25f * Mathf.Deg2Rad;
            Vector3 down = new Vector3(Mathf.Sin(cant) * side, -Mathf.Cos(cant), 0f);
            Vector3 normal = new Vector3(Mathf.Cos(cant) * side, Mathf.Sin(cant), 0f);
            Vector3 root = new Vector3(0.34f * side, FuselageBottom(-2.6f) + 0.1f, -2.3f);
            Surface(part, root, 0.9f, 0f, 1f, root + down * 0.36f + Back * 0.35f, 0.5f, 0f, 1f,
                    Back, normal, down, 0.05f, false, true);
        }

        private static void WingtipMissile(MeshPart body, MeshPart tips, MeshPart rail, float side)
        {
            const float radius = 0.085f;
            float x = 5.12f * side;
            const float y = -0.02f;
            const float tail = -1.25f;
            const float nose = 1.75f;

            // Launch rail between the wing tip and the missile.
            Surface(rail, new Vector3(4.98f * side, 0f, 0.7f), 1.7f, 0f, 1f, new Vector3(x, 0f, 0.6f), 1.6f, 0f, 1f,
                    Back, Vector3.up, new Vector3(side, 0f, 0f), 0.06f, false, false);

            var rings = new List<Vector3[]>();
            for (int i = 0; i <= 24; i++)
            {
                float z = Mathf.Lerp(tail, nose, i / 24f);
                float toNose = Mathf.InverseLerp(nose - 0.4f, nose, z);
                float r = radius * Mathf.Sqrt(Mathf.Max(0f, 1f - toNose * toNose));
                rings.Add(Circle(r, y, z));
                for (int j = 0; j < Around; j++)
                {
                    rings[i][j].x += x;
                }
            }

            Loft(body, rings, true);
            Vector3[] end = Circle(radius, y, tail);
            for (int j = 0; j < Around; j++)
            {
                end[j].x += x;
            }

            Cap(tips, end, Back);

            // Four tail fins and four canards, in a cross.
            foreach (Vector3 dir in new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left })
            {
                Vector3 normal = dir.y != 0f ? Vector3.right : Vector3.up;
                Vector3 centre = new Vector3(x, y, 0f);
                Surface(body, centre + dir * radius * 0.9f + new Vector3(0f, 0f, tail + 0.4f), 0.4f, 0f, 1f,
                        centre + dir * (radius + 0.13f) + new Vector3(0f, 0f, tail + 0.12f), 0.12f, 0f, 1f,
                        Back, normal, dir, 0.08f, false, true);
                Surface(body, centre + dir * radius * 0.9f + new Vector3(0f, 0f, nose - 0.55f), 0.22f, 0f, 1f,
                        centre + dir * (radius + 0.07f) + new Vector3(0f, 0f, nose - 0.64f), 0.1f, 0f, 1f,
                        Back, normal, dir, 0.08f, false, true);
            }
        }

        /// <summary>
        /// A lifting surface with a symmetric airfoil (NACA 4-digit, <paramref name="thickness"/> of
        /// the chord), straight between two sections. Each section has its leading edge, its chord
        /// and the part of the chord built (<c>from</c> and <c>to</c>, 0 = leading edge). Behind a
        /// cut chord the end is closed flat. A control surface (<paramref name="hinged"/>) uses the
        /// back of the airfoil and gets a rounded nose instead of a sharp one.
        /// </summary>
        private static void Surface(MeshPart part,
                                    Vector3 le0, float chord0, float from0, float to0,
                                    Vector3 le1, float chord1, float from1, float to1,
                                    Vector3 chordDir, Vector3 thickDir, Vector3 spanDir, float thickness,
                                    bool capRoot, bool capTip, bool hinged = false)
        {
            const int along = 18;
            var rings = new List<Vector3[]>();
            foreach ((Vector3 le, float chord, float from, float to) in new[] { (le0, chord0, from0, to0), (le1, chord1, from1, to1) })
            {
                // Round the leading edge with more points near it: upper surface from the back
                // to the front, then the lower surface back again.
                var ring = new Vector3[along * 2 - 1];
                for (int k = 0; k < along; k++)
                {
                    float t = (1f - Mathf.Cos(Mathf.PI * k / (along - 1))) * 0.5f;
                    float c = Mathf.Lerp(from, to, t);
                    float half = hinged ? HingedHalfThickness(t, thickness) : HalfThickness(c, thickness);
                    Vector3 point = le + chordDir * (chord * c);
                    ring[along - 1 - k] = point + thickDir * (half * chord);
                    ring[along - 1 + k] = point - thickDir * (half * chord);
                }

                rings.Add(ring);
            }

            Loft(part, rings, false);
            if (to0 < 0.999f || to1 < 0.999f)
            {
                // Blunt end at a hinge line.
                int last = along * 2 - 2;
                Quad(part, rings[0][0], rings[1][0], rings[1][last], rings[0][last], chordDir);
            }

            if (capRoot)
            {
                Cap(part, rings[0], -spanDir);
            }

            if (capTip)
            {
                Cap(part, rings[1], spanDir);
            }
        }

        private static float HalfThickness(float x, float thickness)
        {
            x = Mathf.Clamp01(x);
            return 5f * thickness * (0.2969f * Mathf.Sqrt(x) - 0.126f * x - 0.3516f * x * x + 0.2843f * x * x * x - 0.1036f * x * x * x * x);
        }

        /// <summary>A control surface: round at the hinge, thinning to a sharp trailing edge.</summary>
        private static float HingedHalfThickness(float t, float thickness)
        {
            float nose = Mathf.Sqrt(Mathf.Clamp01(t * 6f));
            return 0.5f * thickness * nose * (1f - t);
        }

        // ---------------------------------------------------------------- mesh helpers

        /// <summary>
        /// Joins rings of points into a surface with smooth normals. The winding is chosen so the
        /// faces look away from the middle of the rings (or along <paramref name="outward"/>), so
        /// Unity draws their outside. <paramref name="inward"/> turns them to face the middle, for
        /// the inside of a pipe.
        /// </summary>
        private static void Loft(MeshPart part, List<Vector3[]> rings, bool closed, Vector3? outward = null, bool inward = false)
        {
            int start = part.Vertices.Count;
            int n = rings[0].Length;
            foreach (Vector3[] ring in rings)
            {
                part.Vertices.AddRange(ring);
            }

            int around = closed ? n : n - 1;
            bool flip = ShouldFlip(rings, closed, outward) != inward;
            for (int i = 0; i < rings.Count - 1; i++)
            {
                for (int j = 0; j < around; j++)
                {
                    int a = start + i * n + j;
                    int b = start + i * n + (j + 1) % n;
                    int c = start + (i + 1) * n + (j + 1) % n;
                    int d = start + (i + 1) * n + j;
                    Triangle(part, a, b, c, flip);
                    Triangle(part, a, c, d, flip);
                }
            }

            SmoothNormals(part, start);
        }

        private static bool ShouldFlip(List<Vector3[]> rings, bool closed, Vector3? outward)
        {
            // Add up how the faces point compared with "away from the middle" and follow the majority.
            float score = 0f;
            int n = rings[0].Length;
            int around = closed ? n : n - 1;
            for (int i = 0; i < rings.Count - 1; i++)
            {
                Vector3 centre = Vector3.zero;
                foreach (Vector3 p in rings[i])
                {
                    centre += p;
                }

                centre /= n;
                for (int j = 0; j < around; j++)
                {
                    Vector3 a = rings[i][j];
                    Vector3 b = rings[i][(j + 1) % n];
                    Vector3 c = rings[i + 1][(j + 1) % n];
                    Vector3 normal = Vector3.Cross(b - a, c - a);
                    Vector3 away = outward ?? (a + b + c) / 3f - centre;
                    score += Vector3.Dot(normal, away);
                }
            }

            return score < 0f;
        }

        private static void Triangle(MeshPart part, int a, int b, int c, bool flip)
        {
            part.Triangles.Add(a);
            part.Triangles.Add(flip ? c : b);
            part.Triangles.Add(flip ? b : c);
        }

        /// <summary>Closes a ring with a flat fan facing <paramref name="facing"/>.</summary>
        private static void Cap(MeshPart part, Vector3[] ring, Vector3 facing)
        {
            Vector3 centre = Vector3.zero;
            foreach (Vector3 p in ring)
            {
                centre += p;
            }

            centre /= ring.Length;
            int start = part.Vertices.Count;
            part.Vertices.Add(centre);
            part.Vertices.AddRange(ring);
            for (int i = 0; i <= ring.Length; i++)
            {
                part.Normals.Add(facing.normalized);
            }

            for (int i = 0; i < ring.Length; i++)
            {
                int a = start + 1 + i;
                int b = start + 1 + (i + 1) % ring.Length;
                Vector3 normal = Vector3.Cross(part.Vertices[a] - centre, part.Vertices[b] - centre);
                Triangle(part, start, a, b, Vector3.Dot(normal, facing) < 0f);
            }
        }

        private static void Quad(MeshPart part, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            int start = part.Vertices.Count;
            part.Vertices.Add(a);
            part.Vertices.Add(b);
            part.Vertices.Add(c);
            part.Vertices.Add(d);
            for (int i = 0; i < 4; i++)
            {
                part.Normals.Add(facing.normalized);
            }

            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0f;
            Triangle(part, start, start + 1, start + 2, flip);
            Triangle(part, start, start + 2, start + 3, flip);
        }

        private static void SmoothNormals(MeshPart part, int start)
        {
            var sums = new Vector3[part.Vertices.Count - start];
            for (int t = 0; t < part.Triangles.Count; t += 3)
            {
                int a = part.Triangles[t];
                if (a < start)
                {
                    continue;
                }

                int b = part.Triangles[t + 1];
                int c = part.Triangles[t + 2];
                Vector3 normal = Vector3.Cross(part.Vertices[b] - part.Vertices[a], part.Vertices[c] - part.Vertices[a]);
                sums[a - start] += normal;
                sums[b - start] += normal;
                sums[c - start] += normal;
            }

            // Points of a ring that meet in one spot (the nose tip) share the direction of the ring.
            foreach (Vector3 sum in sums)
            {
                part.Normals.Add(sum.sqrMagnitude > 1e-12f ? sum.normalized : Vector3.up);
            }
        }
    }
}
