using System;
using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// One building of the city. Created by the CityGenerator, which calls
    /// <see cref="Build"/> with a template and a size. Owns its mesh and has a
    /// box collider so the plane can crash into it.
    /// It can <see cref="Collapse"/> into debris; it then stays in the city list
    /// but is invisible and no longer solid.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider))]
    public class Building : MonoBehaviour
    {
        private BuildingTemplate template;
        private Vector3 size;
        private Mesh mesh;
        private DebrisSettings debris;

        /// <summary>
        /// Raised once, when the building collapses. Lets other systems (scoring, missiles,
        /// sound) react without the building knowing about them.
        /// </summary>
        public event Action<Building> Collapsed;

        /// <summary>Kind of building this is.</summary>
        public BuildingTemplate Template => template;

        /// <summary>Width (x), height (y) and depth (z) in metres.</summary>
        public Vector3 Size => size;

        public float Height => size.y;

        /// <summary>True once the building has fallen down.</summary>
        public bool IsCollapsed { get; private set; }

        /// <summary>Gives the building its shape and materials. Called once, right after creating it.</summary>
        /// <param name="wallTileSize">Metres of wall covered by one repetition of the wall texture.</param>
        /// <param name="debrisSettings">How it breaks apart. Null makes it indestructible.</param>
        public void Build(BuildingTemplate template, Vector3 size, Vector2 wallTileSize,
                          Material wallMaterial, Material roofMaterial, DebrisSettings debrisSettings)
        {
            this.template = template;
            this.size = size;
            debris = debrisSettings;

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

        /// <summary>
        /// Brings the building down: it disappears and breaks into debris pushed by the impact.
        /// Does nothing if it already collapsed or has no debris settings.
        /// </summary>
        /// <param name="impactPoint">World point where it was hit.</param>
        /// <param name="impactVelocity">Velocity of whatever hit it, in m/s.</param>
        public void Collapse(Vector3 impactPoint, Vector3 impactVelocity)
        {
            if (IsCollapsed || debris == null)
            {
                return;
            }

            IsCollapsed = true;
            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.enabled = false;
            GetComponent<BoxCollider>().enabled = false;

            // Rubble looks like the roof (plain concrete); the wall texture would tile tiny windows on each chunk.
            Material rubble = meshRenderer.sharedMaterials[BuildingMeshBuilder.RoofSubMesh];
            BuildingDebris.Spawn(this, debris, impactPoint, impactVelocity, rubble);

            Collapsed?.Invoke(this);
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
