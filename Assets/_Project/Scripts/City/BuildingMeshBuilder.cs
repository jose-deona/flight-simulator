using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// Builds the mesh of a box-shaped building: four walls and a flat roof, with
    /// the pivot at the centre of the base.
    /// The wall texture coordinates are measured in metres (divided by the size of
    /// one texture tile), so windows keep the same size on a small house and on a
    /// skyscraper instead of being stretched like on a scaled cube.
    /// </summary>
    public static class BuildingMeshBuilder
    {
        /// <summary>Sub-mesh drawn with the wall material (first material of the renderer).</summary>
        public const int WallSubMesh = 0;

        /// <summary>Sub-mesh drawn with the roof material (second material of the renderer).</summary>
        public const int RoofSubMesh = 1;

        /// <summary>Size in metres covered by one repetition of the roof texture.</summary>
        private const float RoofTileSize = 10f;

        /// <param name="size">Width (x), height (y) and depth (z) in metres.</param>
        /// <param name="wallTileSize">Metres of wall covered by one repetition of the wall texture.</param>
        public static Mesh Build(Vector3 size, Vector2 wallTileSize)
        {
            var vertices = new List<Vector3>(20);
            var normals = new List<Vector3>(20);
            var uvs = new List<Vector2>(20);
            var wallTriangles = new List<int>(24);
            var roofTriangles = new List<int>(6);

            float halfWidth = size.x / 2f;
            float halfDepth = size.z / 2f;
            Vector3 up = Vector3.up * size.y;

            // Each wall is given by its bottom-left corner and its "right" edge as seen from outside.
            AddWall(new Vector3(-halfWidth, 0f, -halfDepth), Vector3.right * size.x);   // south (-z)
            AddWall(new Vector3(halfWidth, 0f, halfDepth), Vector3.left * size.x);      // north (+z)
            AddWall(new Vector3(halfWidth, 0f, -halfDepth), Vector3.forward * size.z);  // east (+x)
            AddWall(new Vector3(-halfWidth, 0f, halfDepth), Vector3.back * size.z);     // west (-x)

            AddQuad(
                new Vector3(-halfWidth, size.y, -halfDepth),
                Vector3.right * size.x,
                Vector3.forward * size.z,
                new Vector2(size.x, size.z) / RoofTileSize,
                roofTriangles);

            var mesh = new Mesh { name = "Building" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(wallTriangles, WallSubMesh);
            mesh.SetTriangles(roofTriangles, RoofSubMesh);
            mesh.RecalculateBounds();
            return mesh;

            void AddWall(Vector3 bottomLeft, Vector3 right)
            {
                Vector2 tiles = new Vector2(right.magnitude / wallTileSize.x, size.y / wallTileSize.y);
                AddQuad(bottomLeft, right, up, tiles, wallTriangles);
            }

            // A rectangle facing the side from which "right" points right and "edgeUp" points up.
            void AddQuad(Vector3 bottomLeft, Vector3 right, Vector3 edgeUp, Vector2 tiles, List<int> triangles)
            {
                int first = vertices.Count;
                Vector3 normal = Vector3.Cross(right, edgeUp).normalized * -1f;

                vertices.Add(bottomLeft);
                vertices.Add(bottomLeft + right);
                vertices.Add(bottomLeft + right + edgeUp);
                vertices.Add(bottomLeft + edgeUp);

                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(tiles.x, 0f));
                uvs.Add(new Vector2(tiles.x, tiles.y));
                uvs.Add(new Vector2(0f, tiles.y));

                for (int i = 0; i < 4; i++)
                {
                    normals.Add(normal);
                }

                // Clockwise when seen from outside, which is the front face in Unity.
                triangles.Add(first);
                triangles.Add(first + 3);
                triangles.Add(first + 2);
                triangles.Add(first);
                triangles.Add(first + 2);
                triangles.Add(first + 1);
            }
        }
    }
}
