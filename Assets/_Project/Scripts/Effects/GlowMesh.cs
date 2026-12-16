using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Effects
{
    /// <summary>
    /// Meshes for glowing effects, coloured by their vertices so one additive material without a
    /// texture serves them all. Both are built once and shared.
    /// </summary>
    public static class GlowMesh
    {
        private const int Around = 16;

        private static Mesh flame;
        private static Mesh diamond;

        /// <summary>
        /// A jet flame: a cone 1 m wide at its base (z = 0) and 1 m long towards -z, white-blue at
        /// the base, orange in the middle and gone at the tip. Scale it to the nozzle and the thrust.
        /// </summary>
        public static Mesh Flame => flame != null ? flame : flame = BuildFlame();

        /// <summary>
        /// A shock diamond: two cones base to base, 1 m long and 1 m wide, brightest at its waist.
        /// </summary>
        public static Mesh Diamond => diamond != null ? diamond : diamond = BuildDiamond();

        /// <summary>Rings of the flame from the nozzle to the tip: (z, radius, colour).</summary>
        public static readonly (float z, float radius, Color colour)[] FlameProfile =
        {
            // Seen from both sides, so each layer counts twice: the colours stay well below white.
            (0.00f, 0.50f, new Color(0.40f, 0.50f, 1.00f, 0.80f)),
            (-0.08f, 0.47f, new Color(0.50f, 0.55f, 1.00f, 0.60f)),
            (-0.22f, 0.41f, new Color(1.00f, 0.62f, 0.30f, 0.50f)),
            (-0.50f, 0.30f, new Color(1.00f, 0.45f, 0.15f, 0.34f)),
            (-0.75f, 0.18f, new Color(0.85f, 0.28f, 0.08f, 0.15f)),
            (-1.00f, 0.02f, new Color(0.50f, 0.12f, 0.04f, 0.00f)),
        };

        /// <summary>Rings of a shock diamond, from front to back.</summary>
        public static readonly (float z, float radius, Color colour)[] DiamondProfile =
        {
            (0.50f, 0.02f, new Color(1.00f, 0.80f, 0.60f, 0.00f)),
            (0.15f, 0.35f, new Color(1.00f, 0.85f, 0.70f, 0.50f)),
            (0.00f, 0.50f, new Color(1.00f, 0.95f, 0.90f, 0.90f)),
            (-0.15f, 0.35f, new Color(1.00f, 0.85f, 0.70f, 0.50f)),
            (-0.50f, 0.02f, new Color(1.00f, 0.80f, 0.60f, 0.00f)),
        };

        private static Mesh BuildFlame() => Lathe("Flame", FlameProfile);

        private static Mesh BuildDiamond() => Lathe("Shock Diamond", DiamondProfile);

        /// <summary>Turns a profile of rings around the z axis into a closed tube with vertex colours.</summary>
        private static Mesh Lathe(string meshName, (float z, float radius, Color colour)[] rings)
        {
            var vertices = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();

            foreach (var ring in rings)
            {
                for (int i = 0; i < Around; i++)
                {
                    float angle = i * Mathf.PI * 2f / Around;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * ring.radius, Mathf.Sin(angle) * ring.radius, ring.z));
                    colours.Add(ring.colour);
                }
            }

            for (int r = 0; r < rings.Length - 1; r++)
            {
                for (int i = 0; i < Around; i++)
                {
                    int a = r * Around + i;
                    int b = r * Around + (i + 1) % Around;
                    int c = a + Around;
                    int d = b + Around;
                    triangles.Add(a);
                    triangles.Add(c);
                    triangles.Add(b);
                    triangles.Add(b);
                    triangles.Add(c);
                    triangles.Add(d);
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
