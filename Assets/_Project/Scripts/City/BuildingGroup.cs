using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// The walls and roofs of the buildings of one part of the city, in a single mesh. Drawn one by one, the
    /// hundreds of buildings of the city take most of the time of a frame, above all in a browser; together,
    /// each part is drawn once per material.
    /// The CityGenerator calls <see cref="Add"/> for every building and then <see cref="Build"/>.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class BuildingGroup : MonoBehaviour
    {
        private readonly BuildingMeshBuilder builder = new BuildingMeshBuilder();
        private Mesh mesh;

        /// <summary>Adds the walls and the roof of a building.</summary>
        /// <param name="position">Centre of its base, from the position of this group.</param>
        /// <param name="size">Width (x), height (y) and depth (z) in metres.</param>
        /// <param name="wallTileSize">Metres of wall covered by one repetition of the wall texture.</param>
        /// <param name="random">Places what is on its roof.</param>
        /// <returns>Its number in the group, for <see cref="Hide"/>.</returns>
        public int Add(Vector3 position, Vector3 size, Vector2 wallTileSize, Material wallMaterial, Material roofMaterial, System.Random random)
        {
            return builder.Add(position, size, wallTileSize, wallMaterial, roofMaterial, random);
        }

        /// <summary>Makes the mesh, once every building is in.</summary>
        public void Build()
        {
            mesh = builder.Build(out Material[] materials);
            GetComponent<MeshFilter>().sharedMesh = mesh;
            GetComponent<MeshRenderer>().sharedMaterials = materials;
        }

        /// <summary>Stops drawing one building, which has fallen down.</summary>
        public void Hide(int building)
        {
            if (mesh != null)
            {
                builder.Flatten(building, mesh);
            }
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
