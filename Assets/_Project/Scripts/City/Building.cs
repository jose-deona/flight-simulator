using System;
using FlightSimulator.Combat;
using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// One building of the city. Created by the CityGenerator, which calls
    /// <see cref="Build"/> with a template and a size. Owns its mesh and has a
    /// box collider so the plane can crash into it.
    /// It can <see cref="Collapse"/> into debris; it then stays in the city list
    /// but is invisible and no longer solid. Weapons bring it down through
    /// <see cref="IDamageable"/>, once the damage adds up to its structural health.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider))]
    public class Building : MonoBehaviour, IDamageable
    {
        private BuildingTemplate template;
        private Vector3 size;
        private Mesh mesh;
        private DebrisSettings debris;
        private float damageTaken;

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

        /// <summary>Where it was hit (world point) and how fast (m/s) by what brought it down. Only once it has collapsed.</summary>
        public Vector3 ImpactPoint { get; private set; }

        public Vector3 ImpactVelocity { get; private set; }

        /// <summary>
        /// Who to tell about the damage from weapons (building, damage and point) when it is added up somewhere
        /// else, as online, where the host does it for everyone. Then the damage does nothing here. Null for a
        /// building that adds up its own.
        /// </summary>
        public Action<Building, float, Vector3> KeptElsewhere { get; set; }

        /// <summary>
        /// What dealt the last weapon damage, or null. Lets listeners of <see cref="Collapsed"/> (the
        /// score) know who brought it down. A building knocked down by a crashing plane has none,
        /// so flying into it is never credited as a kill.
        /// </summary>
        public GameObject LastDamageSource { get; private set; }

        /// <summary>
        /// Damage it can take before collapsing: taller buildings take more hits.
        /// Zero when it has no debris settings, which makes it indestructible.
        /// </summary>
        public float StructuralHealth => debris != null ? debris.HealthPerMetre * size.y : 0f;

        /// <summary>
        /// Adds up damage from weapons and collapses the building once it reaches its
        /// <see cref="StructuralHealth"/>. The debris spreads out from the building with no
        /// extra push, since a blast or bullets do not shove it the way a crashing plane does.
        /// </summary>
        public void TakeDamage(float amount, Vector3 point, GameObject source)
        {
            // Written this way round it also leaves out a damage that is not a number.
            if (IsCollapsed || debris == null || !(amount > 0f))
            {
                return;
            }

            if (KeptElsewhere != null)
            {
                KeptElsewhere(this, amount, point);
                return;
            }

            damageTaken += amount;
            LastDamageSource = source;
            if (damageTaken >= StructuralHealth)
            {
                Collapse(point, Vector3.zero);
            }
        }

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

            ImpactPoint = impactPoint;
            ImpactVelocity = impactVelocity;
            Remove();

            // Rubble looks like the roof (plain concrete); the wall texture would tile tiny windows on each chunk.
            Material rubble = GetComponent<MeshRenderer>().sharedMaterials[BuildingMeshBuilder.RoofSubMesh];
            BuildingDebris.Spawn(this, debris, impactPoint, impactVelocity, rubble);

            Collapsed?.Invoke(this);
        }

        /// <summary>
        /// Leaves the building as it is long after collapsing, without the debris or telling anyone: it fell
        /// before the player arrived.
        /// </summary>
        public void Remove()
        {
            IsCollapsed = true;
            GetComponent<MeshRenderer>().enabled = false;
            GetComponent<BoxCollider>().enabled = false;
        }

        /// <summary>
        /// Collapses the building when something with a Rigidbody (a plane) hits it hard enough.
        /// Debris and any other <see cref="HarmlessBody"/> are ignored, so falling chunks do not knock down the next building.
        /// </summary>
        private void OnCollisionEnter(Collision collision)
        {
            if (IsCollapsed || debris == null || collision.rigidbody == null)
            {
                return;
            }

            if (collision.rigidbody.GetComponent<HarmlessBody>() != null)
            {
                return;
            }

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < debris.MinImpactSpeed)
            {
                return;
            }

            // The direction from the hit point into the building, at the impact speed. Taken from the
            // geometry instead of relativeVelocity so it does not depend on which body Unity calls first.
            Vector3 impactPoint = collision.GetContact(0).point;
            Vector3 centre = transform.position + Vector3.up * size.y / 2f;
            Vector3 impactVelocity = (centre - impactPoint).normalized * impactSpeed;

            LastDamageSource = null;
            Collapse(impactPoint, impactVelocity);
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
