using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// Builds one mesh with many box-shaped buildings, each with four walls and a flat roof. There is a
    /// sub-mesh for each material.
    /// The wall texture coordinates are measured in metres (divided by the size of
    /// one texture tile), so windows keep the same size on a small house and on a
    /// skyscraper instead of being stretched like on a scaled cube.
    /// </summary>
    public class BuildingMeshBuilder
    {
        /// <summary>Four walls and a roof, with four corners each.</summary>
        private const int VerticesPerBuilding = 20;

        /// <summary>Size in metres covered by one repetition of the roof texture.</summary>
        private const float RoofTileSize = 10f;

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Material> materials = new List<Material>();

        /// <summary>Triangles of each material, in the order of <see cref="materials"/>.</summary>
        private readonly List<List<int>> triangles = new List<List<int>>();

        /// <param name="position">Centre of the base.</param>
        /// <param name="size">Width (x), height (y) and depth (z) in metres.</param>
        /// <param name="wallTileSize">Metres of wall covered by one repetition of the wall texture.</param>
        /// <returns>The number of the building in the mesh.</returns>
        public int Add(Vector3 position, Vector3 size, Vector2 wallTileSize, Material wallMaterial, Material roofMaterial)
        {
            int building = vertices.Count / VerticesPerBuilding;
            List<int> wallTriangles = TrianglesOf(wallMaterial);
            float halfWidth = size.x / 2f;
            float halfDepth = size.z / 2f;
            Vector3 up = Vector3.up * size.y;

            // Each wall is given by its bottom-left corner and its "right" edge as seen from outside.
            AddWall(new Vector3(-halfWidth, 0f, -halfDepth), Vector3.right * size.x);   // south (-z)
            AddWall(new Vector3(halfWidth, 0f, halfDepth), Vector3.left * size.x);      // north (+z)
            AddWall(new Vector3(halfWidth, 0f, -halfDepth), Vector3.forward * size.z);  // east (+x)
            AddWall(new Vector3(-halfWidth, 0f, halfDepth), Vector3.back * size.z);     // west (-x)

            AddQuad(
                position + new Vector3(-halfWidth, size.y, -halfDepth),
                Vector3.right * size.x,
                Vector3.forward * size.z,
                new Vector2(size.x, size.z) / RoofTileSize,
                TrianglesOf(roofMaterial));

            return building;

            void AddWall(Vector3 bottomLeft, Vector3 right)
            {
                Vector2 tiles = new Vector2(right.magnitude / wallTileSize.x, size.y / wallTileSize.y);
                AddQuad(position + bottomLeft, right, up, tiles, wallTriangles);
            }
        }

        /// <param name="subMeshMaterials">The material of each sub-mesh.</param>
        public Mesh Build(out Material[] subMeshMaterials)
        {
            var mesh = new Mesh { name = "Buildings" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++)
            {
                mesh.SetTriangles(triangles[i], i);
            }

            mesh.RecalculateBounds();
            subMeshMaterials = materials.ToArray();
            return mesh;
        }

        /// <summary>Brings every corner of a building of <paramref name="mesh"/> together, so there is nothing of it to draw.</summary>
        public void Flatten(int building, Mesh mesh)
        {
            int first = building * VerticesPerBuilding;
            for (int i = 1; i < VerticesPerBuilding; i++)
            {
                vertices[first + i] = vertices[first];
            }

            mesh.SetVertices(vertices);
        }

        private List<int> TrianglesOf(Material material)
        {
            int index = materials.IndexOf(material);
            if (index < 0)
            {
                index = materials.Count;
                materials.Add(material);
                triangles.Add(new List<int>());
            }

            return triangles[index];
        }

        // A rectangle facing the side from which "right" points right and "edgeUp" points up.
        private void AddQuad(Vector3 bottomLeft, Vector3 right, Vector3 edgeUp, Vector2 tiles, List<int> quadTriangles)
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
            quadTriangles.Add(first);
            quadTriangles.Add(first + 3);
            quadTriangles.Add(first + 2);
            quadTriangles.Add(first);
            quadTriangles.Add(first + 2);
            quadTriangles.Add(first + 1);
        }
    }
}
