using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Model
{
    /// <summary>
    /// The three legs of the landing gear, made in code like the rest of the plane. The main ones fold inwards, into the
    /// belly, and the one of the nose folds backwards. Folded they are inside the body, and are not drawn.
    /// </summary>
    public sealed class LandingGearModel
    {
        private const int Around = 20;
        private const float HingeHeight = -0.3f;
        private const float MainWheel = 0.33f;
        private const float NoseWheel = 0.26f;

        private readonly Transform legs;
        private readonly Transform left;
        private readonly Transform right;
        private readonly Transform nose;
        private readonly List<Mesh> meshes = new List<Mesh>();

        /// <param name="height">Metres from the middle of the plane down to the ground.</param>
        public LandingGearModel(Transform plane, PlaneModel paint, float mainSide, float mainBack, float noseFront, float height)
        {
            Root = new GameObject("LandingGear").transform;
            Root.SetParent(plane, false);
            legs = new GameObject("Legs").transform;
            legs.SetParent(Root, false);

            Material metal = paint != null ? paint.Metal : null;
            Material tyre = paint != null ? paint.Dark : null;
            float length = height + HingeHeight;
            left = CreateLeg("Left Leg", new Vector3(-mainSide, HingeHeight, mainBack), length, MainWheel, 0.2f, metal, tyre);
            right = CreateLeg("Right Leg", new Vector3(mainSide, HingeHeight, mainBack), length, MainWheel, 0.2f, metal, tyre);
            nose = CreateLeg("Nose Leg", new Vector3(0f, HingeHeight, noseFront), length, NoseWheel, 0.16f, metal, tyre);
        }

        /// <summary>Parent of everything, in the axes of the plane.</summary>
        public Transform Root { get; }

        /// <param name="extension">From 0, folded, to 1, down.</param>
        public void Show(float extension)
        {
            legs.gameObject.SetActive(extension > 0.02f);
            float fold = 92f * (1f - Mathf.SmoothStep(0f, 1f, extension));
            left.localRotation = Quaternion.Euler(0f, 0f, fold);
            right.localRotation = Quaternion.Euler(0f, 0f, -fold);
            nose.localRotation = Quaternion.Euler(fold, 0f, 0f);
        }

        /// <summary>Meshes created from code are not freed with their objects.</summary>
        public void Destroy()
        {
            foreach (Mesh mesh in meshes)
            {
                Object.Destroy(mesh);
            }
        }

        private Transform CreateLeg(string name, Vector3 hinge, float length, float wheelRadius, float wheelWidth, Material metal, Material tyre)
        {
            var vertices = new List<Vector3>();
            var metalTriangles = new List<int>();
            var tyreTriangles = new List<int>();
            float axle = -(length - wheelRadius);

            // The leg, thinner in its lower half, which slides into the upper one, a brace and the axle.
            AddTube(vertices, metalTriangles, new Vector3(0f, 0.05f, 0f), new Vector3(0f, axle * 0.55f, 0f), 0.075f);
            AddTube(vertices, metalTriangles, new Vector3(0f, axle * 0.5f, 0f), new Vector3(0f, axle, 0f), 0.045f);
            AddTube(vertices, metalTriangles, new Vector3(0f, 0f, 0.45f), new Vector3(0f, axle * 0.55f, 0f), 0.03f);
            AddTube(vertices, metalTriangles, new Vector3(-wheelWidth * 0.62f, axle, 0f), new Vector3(wheelWidth * 0.62f, axle, 0f), wheelRadius * 0.45f);

            // The tyre, with its shoulders rounded.
            float half = wheelWidth / 2f;
            AddTube(vertices, tyreTriangles, new Vector3(-half * 0.7f, axle, 0f), new Vector3(half * 0.7f, axle, 0f), wheelRadius);
            AddTube(vertices, tyreTriangles, new Vector3(-half, axle, 0f), new Vector3(half, axle, 0f), wheelRadius * 0.9f);

            var mesh = new Mesh { name = name, subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, new Vector2[vertices.Count]);
            mesh.SetTriangles(metalTriangles, 0);
            mesh.SetTriangles(tyreTriangles, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            meshes.Add(mesh);

            var go = new GameObject(name);
            go.transform.SetParent(legs, false);
            go.transform.localPosition = hinge;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { metal, tyre };
            return go.transform;
        }

        /// <summary>A closed cylinder between two points.</summary>
        private static void AddTube(List<Vector3> vertices, List<int> triangles, Vector3 from, Vector3 to, float radius)
        {
            Quaternion facing = Quaternion.FromToRotation(Vector3.forward, to - from);
            int side = vertices.Count;
            for (int i = 0; i < Around; i++)
            {
                float angle = i * 2f * Mathf.PI / Around;
                Vector3 rim = facing * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;

                // Twice, so that the side is smooth and the ends are flat.
                vertices.Add(from + rim);
                vertices.Add(to + rim);
                vertices.Add(from + rim);
                vertices.Add(to + rim);
            }

            int centres = vertices.Count;
            vertices.Add(from);
            vertices.Add(to);
            for (int i = 0; i < Around; i++)
            {
                int a = side + i * 4;
                int b = side + (i + 1) % Around * 4;
                triangles.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                triangles.AddRange(new[] { centres, b + 2, a + 2, centres + 1, a + 3, b + 3 });
            }
        }
    }
}
