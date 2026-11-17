using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// One building of the city. Created by the CityGenerator, which calls
    /// <see cref="Build"/> with a template and a size. Owns its mesh and has a
    /// box collider so the plane can crash into it.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider))]
    public class Building : MonoBehaviour
    {
        private BuildingTemplate template;
        private Vector3 size;
        private Mesh mesh;

        /// <summary>Kind of building this is.</summary>
        public BuildingTemplate Template => template;

        /// <summary>Width (x), height (y) and depth (z) in metres.</summary>
        public Vector3 Size => size;

        public float Height => size.y;

        /// <summary>Gives the building its shape and materials. Called once, right after creating it.</summary>
        /// <param name="wallTileSize">Metres of wall covered by one repetition of the wall texture.</param>
        public void Build(BuildingTemplate template, Vector3 size, Vector2 wallTileSize, Material wallMaterial, Material roofMaterial)
        {
            this.template = template;
            this.size = size;

            mesh = BuildingMeshBuilder.Build(size, wallTileSize);
            GetComponent<MeshFilter>().sharedMesh = mesh;

            var materials = new Material[2];
            materials[BuildingMeshBuilder.WallSubMesh] = wallMaterial;
            materials[BuildingMeshBuilder.RoofSubMesh] = roofMaterial;
            GetComponent<MeshRenderer>().sharedMaterials = materials;

            var box = GetComponent<BoxCollider>();
            box.size = size;
            box.center = new Vector3(0f, size.y / 2f, 0f);
        }

        /// <summary>Meshes created from code are not freed with the GameObject, so free it here.</summary>
        private void OnDestroy()
        {
            if (mesh != null)
            {
                Destroy(mesh);
            }
        }
    }
}
