using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Model
{
    /// <summary>
    /// Swaps the boxes a plane prefab is drawn with for the fighter built by
    /// <see cref="PlaneMeshBuilder"/>. Each box keeps its name, place and collider, so physics,
    /// crashes and the control surfaces work as before; only what is drawn changes.
    ///
    /// The prefabs keep their scaled boxes, which is what the editor shows. When the game starts,
    /// each part gets its mesh, its scale goes back to 1, and its box collider takes the old scale
    /// into its size, so it covers the same space.
    ///
    /// The meshes are built once and shared by every plane with the same layout (Flyweight).
    /// </summary>
    public class PlaneModel : MonoBehaviour
    {
        [Tooltip("Paint of the airframe. Each plane can have its own.")]
        [SerializeField] private Material body;

        [Tooltip("Nose cone.")]
        [SerializeField] private Material radome;

        [Tooltip("Canopy glass. Transparent; seen from inside, its faces are culled, so the pilot sees out.")]
        [SerializeField] private Material glass;

        [Tooltip("Canopy frame and engine nozzle.")]
        [SerializeField] private Material metal;

        [Tooltip("Intake mouth, inside of the nozzle and missile seekers.")]
        [SerializeField] private Material dark;

        [Tooltip("Missile bodies.")]
        [SerializeField] private Material missile;

        /// <summary>Meshes already built, by part name and position, shared by all planes.</summary>
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        /// <summary>The builder's output, made on first use. It never changes, so it is built once.</summary>
        private static List<MeshPart> parts;

        /// <summary>For the parts that other components add to the plane, such as the landing gear.</summary>
        public Material Metal => metal;
        public Material Dark => dark;

        private void Awake()
        {
            parts ??= PlaneMeshBuilder.Build();

            // Every part of the builder, grouped by the prefab object it goes on, in build order.
            var byTarget = new Dictionary<string, List<MeshPart>>();
            var order = new List<string>();
            foreach (MeshPart part in parts)
            {
                if (!byTarget.TryGetValue(part.Name, out List<MeshPart> group))
                {
                    group = new List<MeshPart>();
                    byTarget.Add(part.Name, group);
                    order.Add(part.Name);
                }

                group.Add(part);
            }

            foreach (string targetName in order)
            {
                Transform target = FindChild(transform, targetName);
                if (target == null)
                {
                    Debug.LogWarning($"{name} has no part called {targetName}: it keeps its old look there.", this);
                    continue;
                }

                Apply(target, byTarget[targetName]);
            }
        }

        /// <summary>Puts the mesh of <paramref name="group"/> on <paramref name="target"/>.</summary>
        private void Apply(Transform target, List<MeshPart> group)
        {
            var filter = target.GetComponent<MeshFilter>();
            var renderer = target.GetComponent<MeshRenderer>();
            if (filter == null || renderer == null)
            {
                return;
            }

            UnscaleKeepingCollider(target);

            // Where the part sits in the plane's axes, at rest. The builder works in the plane's axes,
            // so moving its vertices by this puts them in the part's own axes.
            Vector3 offset = transform.InverseTransformPoint(target.position);
            string key = $"{target.name} {offset.x:F3} {offset.y:F3} {offset.z:F3}";
            if (!Meshes.TryGetValue(key, out Mesh mesh))
            {
                mesh = BuildMesh(target.name, group, offset);
                Meshes.Add(key, mesh);
            }

            filter.sharedMesh = mesh;

            var materials = new Material[group.Count];
            for (int i = 0; i < group.Count; i++)
            {
                materials[i] = MaterialFor(group[i].Paint, renderer.sharedMaterial);
            }

            renderer.sharedMaterials = materials;
        }

        /// <summary>
        /// Sets the part's scale to 1 and grows its box collider by the old scale, so the collider
        /// covers the same space and the mesh is drawn at its real size.
        /// </summary>
        private static void UnscaleKeepingCollider(Transform target)
        {
            Vector3 scale = target.localScale;
            if (scale == Vector3.one)
            {
                return;
            }

            if (target.TryGetComponent(out BoxCollider box))
            {
                box.center = Vector3.Scale(box.center, scale);
                box.size = Vector3.Scale(box.size, scale);
            }

            target.localScale = Vector3.one;
        }

        /// <summary>One mesh with a submesh per builder part, moved into the part's own axes.</summary>
        private static Mesh BuildMesh(string meshName, List<MeshPart> group, Vector3 offset)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var skin = new List<Vector2>();
            var submeshes = new List<int[]>();
            foreach (MeshPart part in group)
            {
                int start = vertices.Count;
                // The builder gives each part's vertices around its pivot (a hinge, or the plane's origin).
                Vector3 shift = part.Pivot - offset;
                foreach (Vector3 vertex in part.Vertices)
                {
                    vertices.Add(vertex + shift);
                    skin.Add(OnSkin(part.Name, vertex + part.Pivot) / PlanePaintwork.TileSize);
                }

                normals.AddRange(part.Normals);

                var triangles = new int[part.Triangles.Count];
                for (int i = 0; i < triangles.Length; i++)
                {
                    triangles[i] = part.Triangles[i] + start;
                }

                submeshes.Add(triangles);
            }

            var mesh = new Mesh { name = meshName };
            if (vertices.Count > 65535)
            {
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, skin);
            mesh.subMeshCount = submeshes.Count;
            for (int i = 0; i < submeshes.Count; i++)
            {
                mesh.SetTriangles(submeshes[i], i);
            }

            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>
        /// Where a point of the plane falls on its flat skin, in metres: across it and along it. The left and the
        /// right side are the same, so there is no seam along the belly.
        /// </summary>
        private static Vector2 OnSkin(string partName, Vector3 point)
        {
            const float bodyRadius = 0.6f;
            float across = partName switch
            {
                "Fuselage" => Mathf.Atan2(Mathf.Abs(point.x), point.y) * bodyRadius,
                "Tail" or "Rudder" => point.y,
                _ => Mathf.Abs(point.x),
            };
            return new Vector2(across, point.z);
        }

        /// <summary>The material for a paint; anything not set falls back to what the box had.</summary>
        private Material MaterialFor(PlanePaint paint, Material fallback)
        {
            Material chosen = paint switch
            {
                PlanePaint.Body => body != null ? PlanePaintwork.On(body) : null,
                PlanePaint.Radome => radome,
                PlanePaint.Glass => glass,
                PlanePaint.Metal => metal,
                PlanePaint.Dark => dark,
                PlanePaint.Missile => missile,
                _ => null,
            };
            return chosen != null ? chosen : fallback;
        }

        /// <summary>The first child anywhere below <paramref name="parent"/> with this name.</summary>
        private static Transform FindChild(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName)
                {
                    return child;
                }

                Transform found = FindChild(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
