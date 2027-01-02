using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// A piece of ground, made of a grid that can have a square hole in its middle for the piece inside it, and another
    /// gap anywhere for something that lies flat on the ground.
    /// </summary>
    public static class LandMesh
    {
        /// <param name="halfSize">Metres from the centre to the edge.</param>
        /// <param name="halfHole">Metres from the centre to the edge of the hole. 0 for no hole.</param>
        /// <param name="spacing">Metres between the lines of the grid, more or less.</param>
        /// <param name="uvAt">Place in the texture of each point, given in metres from the centre.</param>
        /// <param name="heightAt">Null for flat ground.</param>
        /// <param name="gap">Ground to leave out, in metres from the centre. Null for none.</param>
        public static Mesh Build(string name, float halfSize, float halfHole, float spacing, Func<float, float, Vector2> uvAt,
                                 Func<float, float, float> heightAt = null, Rect? gap = null)
        {
            List<float> columns = Lines(halfSize, halfHole, spacing);
            List<float> rows = Lines(halfSize, halfHole, spacing);
            if (gap.HasValue)
            {
                AddEdges(columns, gap.Value.xMin, gap.Value.xMax);
                AddEdges(rows, gap.Value.yMin, gap.Value.yMax);
            }

            int count = columns.Count;
            var vertices = new Vector3[count * rows.Count];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector4[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new List<int>(vertices.Length * 6);

            for (int row = 0; row < rows.Count; row++)
            {
                for (int column = 0; column < count; column++)
                {
                    int i = row * count + column;
                    float x = columns[column];
                    float z = rows[row];
                    vertices[i] = new Vector3(x, heightAt != null ? heightAt(x, z) : 0f, z);
                    normals[i] = NormalAt(x, z, heightAt);
                    tangents[i] = new Vector4(1f, 0f, 0f, -1f);
                    uvs[i] = uvAt(x, z);

                    bool isLast = row == rows.Count - 1 || column == count - 1;
                    if (!isLast && !IsInHole(x, columns[column + 1], z, rows[row + 1], halfHole)
                        && !(gap.HasValue && gap.Value.Contains(new Vector2(x + columns[column + 1], z + rows[row + 1]) / 2f)))
                    {
                        triangles.AddRange(new[] { i, i + count, i + count + 1, i, i + count + 1, i + 1 });
                    }
                }
            }

            var mesh = new Mesh { name = name, vertices = vertices, normals = normals, tangents = tangents, uv = uvs };
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        /// <summary>From one edge to the other, with a line on each edge of the hole.</summary>
        private static List<float> Lines(float halfSize, float halfHole, float spacing)
        {
            var lines = new List<float>();
            if (halfHole > 0f)
            {
                AddLines(lines, -halfSize, -halfHole, spacing);
                AddLines(lines, -halfHole, halfHole, spacing * 4f);
                AddLines(lines, halfHole, halfSize, spacing);
            }
            else
            {
                AddLines(lines, -halfSize, halfSize, spacing);
            }

            lines.Add(halfSize);
            return lines;
        }

        /// <summary>Two more lines, in their place, so that the gap has straight sides.</summary>
        private static void AddEdges(List<float> lines, float from, float to)
        {
            lines.Add(from);
            lines.Add(to);
            lines.Sort();
        }

        /// <summary>All but the last one, which starts the next stretch.</summary>
        private static void AddLines(List<float> lines, float from, float to, float spacing)
        {
            int steps = Mathf.Max(1, Mathf.RoundToInt((to - from) / spacing));
            for (int i = 0; i < steps; i++)
            {
                lines.Add(Mathf.Lerp(from, to, (float)i / steps));
            }
        }

        private static bool IsInHole(float left, float right, float bottom, float top, float halfHole)
        {
            return Mathf.Abs(left + right) / 2f < halfHole && Mathf.Abs(bottom + top) / 2f < halfHole;
        }

        private static Vector3 NormalAt(float x, float z, Func<float, float, float> heightAt)
        {
            const float step = 40f;
            if (heightAt == null)
            {
                return Vector3.up;
            }

            float slopeX = heightAt(x - step, z) - heightAt(x + step, z);
            float slopeZ = heightAt(x, z - step) - heightAt(x, z + step);
            return new Vector3(slopeX, 2f * step, slopeZ).normalized;
        }
    }
}
