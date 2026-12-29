using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FlightSimulator.City
{
    /// <summary>
    /// Draws thousands of trees as a few meshes, one for each square of land, so that the ones out of sight are
    /// not drawn. Each tree is a trunk and a lumpy ball of leaves, of a few triangles. They have no colliders: planes and
    /// rubble go through them.
    /// </summary>
    public sealed class TreeField
    {
        private const int Sides = 7;
        private const int Rings = 3;
        private const int CrownVertices = Sides * Rings + 2;
        private const int TrunkSides = 3;
        private const int VerticesPerTree = CrownVertices + 2 * TrunkSides;

        /// <summary>Side of the squares of land, in metres.</summary>
        private const float SquareSize = 450f;

        private static readonly Vector3[] Crown = MakeCrown();
        private static readonly int[] ShapeTriangles = MakeTriangles();

        private readonly Dictionary<Vector2Int, List<Tree>> squares = new Dictionary<Vector2Int, List<Tree>>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly System.Random random;

        public TreeField(System.Random random)
        {
            this.random = random;
        }

        private struct Tree
        {
            public Vector3 Base;
            public Vector3 Size;
        }

        /// <param name="position">Where it stands.</param>
        /// <param name="radius">Metres from its middle to the tips of its branches.</param>
        public void Add(Vector3 position, float radius)
        {
            var square = new Vector2Int(Mathf.FloorToInt(position.x / SquareSize), Mathf.FloorToInt(position.z / SquareSize));
            if (!squares.TryGetValue(square, out List<Tree> trees))
            {
                trees = new List<Tree>();
                squares.Add(square, trees);
            }

            trees.Add(new Tree { Base = position, Size = new Vector3(radius, radius * random.Range(1.05f, 1.6f), radius) });
        }

        /// <summary>Makes the objects, once every tree is in.</summary>
        public void Build(Transform parent, Material material, bool castShadows)
        {
            foreach (List<Tree> trees in squares.Values)
            {
                Mesh mesh = BuildMesh(trees);
                meshes.Add(mesh);

                var go = new GameObject("Trees");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
        }

        /// <summary>Meshes created from code are not freed with their objects.</summary>
        public void Destroy()
        {
            foreach (Mesh mesh in meshes)
            {
                Object.Destroy(mesh);
            }

            meshes.Clear();
        }

        private Mesh BuildMesh(List<Tree> trees)
        {
            var vertices = new Vector3[trees.Count * VerticesPerTree];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[trees.Count * ShapeTriangles.Length];

            for (int tree = 0; tree < trees.Count; tree++)
            {
                int first = tree * VerticesPerTree;
                Vector3 size = trees[tree].Size;
                Vector3 centre = trees[tree].Base + Vector3.up * size.y * 1.45f;

                // Each tree has the green of its own part of the texture, above the bark.
                var place = new Vector2(random.Range(0f, 1f), random.Range(0.4f, 0.72f));
                float angle = random.Range(0f, 2f * Mathf.PI);
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                for (int i = 0; i < CrownVertices; i++)
                {
                    Vector3 point = Crown[i] * random.Range(0.85f, 1.15f);
                    var turned = new Vector3(point.x * cos - point.z * sin, point.y, point.x * sin + point.z * cos);
                    vertices[first + i] = centre + Vector3.Scale(turned, size);

                    // A little towards the sky, which lights the leaves better than their real shape.
                    normals[first + i] = (turned + Vector3.up * 0.3f).normalized;
                    uvs[first + i] = place + new Vector2(point.x + 0.3f * point.z, point.y) * 0.17f;
                }

                for (int side = 0; side < TrunkSides; side++)
                {
                    float around = 2f * Mathf.PI * side / TrunkSides;
                    var outwards = new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around));
                    int low = first + CrownVertices + 2 * side;
                    vertices[low] = trees[tree].Base + outwards * size.x * 0.09f;
                    vertices[low + 1] = centre + outwards * size.x * 0.05f;
                    normals[low] = normals[low + 1] = outwards;
                    uvs[low] = uvs[low + 1] = new Vector2((float)side / TrunkSides, GroundTextures.BarkHeight / 2f);
                }

                for (int i = 0; i < ShapeTriangles.Length; i++)
                {
                    triangles[tree * ShapeTriangles.Length + i] = first + ShapeTriangles[i];
                }
            }

            var mesh = new Mesh
            {
                name = "Trees",
                indexFormat = vertices.Length > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = vertices,
                normals = normals,
                uv = uvs,
                triangles = triangles,
            };
            return mesh;
        }

        /// <summary>The bottom, the rings from bottom to top and the top, 1 metre around the middle.</summary>
        private static Vector3[] MakeCrown()
        {
            var shape = new Vector3[CrownVertices];
            shape[0] = Vector3.down;
            shape[CrownVertices - 1] = Vector3.up;
            for (int ring = 0; ring < Rings; ring++)
            {
                float polar = Mathf.PI * (ring + 1) / (Rings + 1);
                for (int side = 0; side < Sides; side++)
                {
                    float around = 2f * Mathf.PI * (side + 0.5f * (ring % 2)) / Sides;
                    float lump = 1f + 0.2f * Mathf.Sin(side * 5.3f + ring * 3.1f);
                    shape[1 + ring * Sides + side] = lump * new Vector3(
                        Mathf.Sin(polar) * Mathf.Cos(around), -Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(around));
                }
            }

            return shape;
        }

        private static int[] MakeTriangles()
        {
            var triangles = new List<int>();
            int top = CrownVertices - 1;
            for (int side = 0; side < Sides; side++)
            {
                int next = (side + 1) % Sides;
                triangles.AddRange(new[] { 0, 1 + side, 1 + next });
                for (int ring = 0; ring < Rings - 1; ring++)
                {
                    int low = 1 + ring * Sides;
                    int high = low + Sides;
                    triangles.AddRange(new[] { low + side, high + side, high + next, low + side, high + next, low + next });
                }

                int last = 1 + (Rings - 1) * Sides;
                triangles.AddRange(new[] { last + side, top, last + next });
            }

            for (int side = 0; side < TrunkSides; side++)
            {
                int low = CrownVertices + 2 * side;
                int next = CrownVertices + 2 * ((side + 1) % TrunkSides);
                triangles.AddRange(new[] { low, low + 1, next + 1, low, next + 1, next });
            }

            return triangles.ToArray();
        }
    }
}
