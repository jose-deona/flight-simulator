using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// Builds one mesh with many box-shaped buildings, each with four walls and a flat roof with a parapet,
    /// a lift house and some machines on it. There is a sub-mesh for each material.
    /// The wall texture coordinates are measured in metres (divided by the size of
    /// one texture tile), so windows keep the same size on a small house and on a
    /// skyscraper instead of being stretched like on a scaled cube.
    /// </summary>
    public class BuildingMeshBuilder
    {
        /// <summary>Size in metres covered by one repetition of the roof texture.</summary>
        private const float RoofTileSize = 10f;

        // What is on the roofs, in metres.
        private const float ParapetWidth = 0.5f;
        private const float ParapetHeight = 1.1f;
        private const float MinHeightWithLift = 14f;
        private const float MinHeightWithMast = 170f;

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector4> tangents = new List<Vector4>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Material> materials = new List<Material>();

        /// <summary>Triangles of each material, in the order of <see cref="materials"/>.</summary>
        private readonly List<List<int>> triangles = new List<List<int>>();

        /// <summary>First vertex of each building.</summary>
        private readonly List<int> firstVertices = new List<int>();

        /// <param name="position">Centre of the base.</param>
        /// <param name="size">Width (x), height (y) and depth (z) in metres.</param>
        /// <param name="wallTileSize">Metres of wall covered by one repetition of the wall texture.</param>
        /// <param name="random">Places what is on the roof.</param>
        /// <returns>The number of the building in the mesh.</returns>
        public int Add(Vector3 position, Vector3 size, Vector2 wallTileSize, Material wallMaterial, Material roofMaterial, System.Random random)
        {
            firstVertices.Add(vertices.Count);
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
            AddRoofDetails(position + up, size, random, TrianglesOf(roofMaterial));

            return firstVertices.Count - 1;

            void AddWall(Vector3 bottomLeft, Vector3 right)
            {
                Vector2 tiles = new Vector2(right.magnitude / wallTileSize.x, size.y / wallTileSize.y);
                AddQuad(position + bottomLeft, right, up, tiles, wallTriangles);
            }
        }

        /// <param name="roof">Centre of the roof.</param>
        private void AddRoofDetails(Vector3 roof, Vector3 size, System.Random random, List<int> roofTriangles)
        {
            float edgeX = (size.x - ParapetWidth) / 2f;
            float edgeZ = (size.z - ParapetWidth) / 2f;
            var alongX = new Vector3(size.x, ParapetHeight, ParapetWidth);
            var alongZ = new Vector3(ParapetWidth, ParapetHeight, size.z - 2f * ParapetWidth);
            AddBox(roof + Vector3.forward * edgeZ, alongX, roofTriangles);
            AddBox(roof + Vector3.back * edgeZ, alongX, roofTriangles);
            AddBox(roof + Vector3.right * edgeX, alongZ, roofTriangles);
            AddBox(roof + Vector3.left * edgeX, alongZ, roofTriangles);

            if (size.y < MinHeightWithLift)
            {
                return;
            }

            var liftSize = new Vector3(size.x * random.Range(0.25f, 0.45f), random.Range(2.5f, 4.5f), size.z * random.Range(0.25f, 0.4f));
            AddBox(RandomPoint(0.15f), liftSize, roofTriangles);

            int machines = random.RangeInclusive(3, 6);
            for (int i = 0; i < machines; i++)
            {
                AddBox(RandomPoint(0.38f), new Vector3(random.Range(1.2f, 3f), random.Range(1f, 2.2f), random.Range(1.2f, 3f)), roofTriangles);
            }

            if (size.y > MinHeightWithMast && random.Chance(0.5f))
            {
                AddBox(roof, new Vector3(0.6f, random.Range(14f, 26f), 0.6f), roofTriangles);
            }

            Vector3 RandomPoint(float reach)
            {
                return roof + new Vector3(random.Range(-reach, reach) * size.x, 0f, random.Range(-reach, reach) * size.z);
            }
        }

        /// <summary>A box without its bottom face.</summary>
        /// <param name="position">Centre of the base.</param>
        private void AddBox(Vector3 position, Vector3 size, List<int> boxTriangles)
        {
            Vector3 x = Vector3.right * size.x;
            Vector3 y = Vector3.up * size.y;
            Vector3 z = Vector3.forward * size.z;
            Vector3 corner = position - (x + z) / 2f;
            AddQuad(corner, x, y, new Vector2(size.x, size.y) / RoofTileSize, boxTriangles);
            AddQuad(corner + x + z, -x, y, new Vector2(size.x, size.y) / RoofTileSize, boxTriangles);
            AddQuad(corner + x, z, y, new Vector2(size.z, size.y) / RoofTileSize, boxTriangles);
            AddQuad(corner + z, -z, y, new Vector2(size.z, size.y) / RoofTileSize, boxTriangles);
            AddQuad(corner + y, x, z, new Vector2(size.x, size.z) / RoofTileSize, boxTriangles);
        }

        /// <param name="subMeshMaterials">The material of each sub-mesh.</param>
        public Mesh Build(out Material[] subMeshMaterials)
        {
            var mesh = new Mesh { name = "Buildings" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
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
            int first = firstVertices[building];
            int end = building + 1 < firstVertices.Count ? firstVertices[building + 1] : vertices.Count;
            for (int i = first + 1; i < end; i++)
            {
                vertices[i] = vertices[first];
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

            // The texture runs along "right"; the -1 says that its other axis goes up and not down.
            Vector4 tangent = right.normalized;
            tangent.w = -1f;
            for (int i = 0; i < 4; i++)
            {
                normals.Add(normal);
                tangents.Add(tangent);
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
