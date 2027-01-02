using System.Collections.Generic;
using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.Rendering;

namespace FlightSimulator.City
{
    /// <summary>
    /// The lights of the <see cref="Runway"/>: white along its edges, green at its ends and a line of them leading to
    /// each end. Next to where the planes touch down there are four more, as on a real one, that tell how high a plane
    /// comes in: two red and two white is right, more red is too low and more white too high.
    /// For whoever needs more help, the way down can also be drawn as gates in the air to fly through.
    /// </summary>
    public sealed class RunwayLights : MonoBehaviour
    {
        private static readonly Color White = new Color(2.2f, 2f, 1.6f);
        private static readonly Color Green = new Color(0.2f, 2.4f, 0.7f);
        private static readonly Color Red = new Color(3f, 0.15f, 0.08f);
        private static readonly Color GateColor = new Color(0.1f, 1.1f, 0.6f);

        private const float EdgeSpacing = 50f;
        private const float EndSpacing = 4.5f;
        private const float LeadSpacing = 30f;
        private const float LeadLength = 420f;
        private const float LampRadius = 0.35f;

        /// <summary>Metres between the gates, and how far from the touchdown the first one and the last one are.</summary>
        private const float GateSpacing = 300f;
        private const float FirstGate = 500f;
        private const float LastGate = 3200f;

        /// <summary>Lamps that show the height, and the angles over the way down, in degrees, at which each turns white.</summary>
        private static readonly float[] HeightLampAngles = { -0.8f, -0.25f, 0.25f, 0.8f };
        private const float HeightLampSpacing = 9f;

        /// <summary>Radius of a height lamp for each metre to the eye, so that it can be seen from far away, and its limits.</summary>
        private const float HeightLampGrowth = 0.0016f;
        private const float MinHeightLamp = 0.5f;
        private const float MaxHeightLamp = 6f;

        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly Mesh[] heightLamps = new Mesh[2];
        private readonly GameObject[] gates = new GameObject[2];
        private readonly LandingApproach[] approaches = new LandingApproach[2];
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();

        public static RunwayLights Create(Runway runway, Material glow)
        {
            var go = new GameObject("Runway Lights");
            go.transform.SetParent(runway.transform, false);
            var lights = go.AddComponent<RunwayLights>();
            lights.AddLamps();
            lights.CreateObject("Lamps", glow, lights.TakeMesh("Runway Lamps"));
            for (int end = 0; end < 2; end++)
            {
                lights.approaches[end] = runway.Approach(reversed: end == 1);
                lights.heightLamps[end] = lights.TakeMesh("Height Lamps");
                lights.CreateObject("Height Lamps", glow, lights.heightLamps[end]);
                lights.AddGates(lights.approaches[end]);
                lights.gates[end] = lights.CreateObject("Way Down", glow, lights.TakeMesh("Way Down"));
                lights.gates[end].SetActive(false);
            }

            return lights;
        }

        /// <summary>Shows or hides the gates of the way down to each end.</summary>
        public void ShowGates(bool north, bool south)
        {
            gates[0].SetActive(north);
            gates[1].SetActive(south);
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view == null)
            {
                return;
            }

            for (int end = 0; end < 2; end++)
            {
                DrawHeightLamps(heightLamps[end], approaches[end], view.transform.position);
            }
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in meshes)
            {
                Destroy(mesh);
            }
        }

        private void DrawHeightLamps(Mesh mesh, in LandingApproach approach, Vector3 eye)
        {
            Vector3 foot = approach.PathPoint(0f);
            Vector3 toEye = eye - foot;
            float distance = approach.DistanceFrom(eye);
            float above = Mathf.Atan2(toEye.y, Mathf.Max(distance, 1f)) * Mathf.Rad2Deg - LandingApproach.PathAngle;
            float radius = Mathf.Clamp(toEye.magnitude * HeightLampGrowth, MinHeightLamp, MaxHeightLamp);
            float spacing = Mathf.Max(HeightLampSpacing, radius * 3f);
            for (int i = 0; i < HeightLampAngles.Length; i++)
            {
                // To the left of the runway. The one closest to it is the first to turn red.
                float side = -(Runway.Width / 2f + 12f + i * spacing);
                Color color = distance <= 0f ? Color.black : above > HeightLampAngles[HeightLampAngles.Length - 1 - i] ? White : Red;
                AddLamp(transform.InverseTransformPoint(foot + approach.Right * side + Vector3.up * radius), radius, color);
            }

            Fill(mesh);
        }

        private void AddLamps()
        {
            const float height = 0.4f;
            float half = Runway.Length / 2f;
            float edge = Runway.Width / 2f + 1.5f;
            for (float z = -half; z <= half; z += EdgeSpacing)
            {
                AddLamp(new Vector3(-edge, height, z), LampRadius, White);
                AddLamp(new Vector3(edge, height, z), LampRadius, White);
            }

            foreach (float end in new[] { -1f, 1f })
            {
                for (float x = -edge + EndSpacing; x < edge - 1f; x += EndSpacing)
                {
                    AddLamp(new Vector3(x, height, end * (half + 2f)), LampRadius, Green);
                }

                for (float away = LeadSpacing; away <= LeadLength; away += LeadSpacing)
                {
                    // A wider row at 300 m, as on a real one.
                    int halfRow = Mathf.Approximately(away, 300f) ? 5 : 1;
                    for (int i = -halfRow; i <= halfRow; i++)
                    {
                        AddLamp(new Vector3(i * 2.5f, height, end * (half + away)), LampRadius, White);
                    }
                }
            }
        }

        /// <summary>Square frames on the way down, smaller the closer they are to the runway.</summary>
        private void AddGates(in LandingApproach approach)
        {
            for (float distance = FirstGate; distance <= LastGate; distance += GateSpacing)
            {
                float half = Mathf.Lerp(18f, 55f, Mathf.InverseLerp(FirstGate, LastGate, distance));
                float thickness = half * 0.035f;
                Vector3 centre = transform.InverseTransformPoint(approach.PathPoint(distance));

                // Around where the plane flies, but never into the ground.
                float low = Mathf.Max(centre.y - half, 2f);
                float high = centre.y + half;
                AddBar(new Vector3(centre.x - half, low, centre.z), new Vector3(centre.x + half, low + thickness, centre.z));
                AddBar(new Vector3(centre.x - half, high - thickness, centre.z), new Vector3(centre.x + half, high, centre.z));
                AddBar(new Vector3(centre.x - half, low, centre.z), new Vector3(centre.x - half + thickness, high, centre.z));
                AddBar(new Vector3(centre.x + half - thickness, low, centre.z), new Vector3(centre.x + half, high, centre.z));
            }
        }

        private void AddBar(Vector3 min, Vector3 max)
        {
            int first = vertices.Count;
            vertices.Add(min);
            vertices.Add(new Vector3(min.x, max.y, min.z));
            vertices.Add(max);
            vertices.Add(new Vector3(max.x, min.y, max.z));
            for (int i = 0; i < 4; i++)
            {
                colors.Add(GateColor);
            }

            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        /// <summary>A lamp: a small octahedron, which looks the same from everywhere.</summary>
        private void AddLamp(Vector3 centre, float radius, Color color)
        {
            int first = vertices.Count;
            foreach (Vector3 direction in new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.forward, Vector3.left, Vector3.back })
            {
                vertices.Add(centre + direction * radius);
                colors.Add(color);
            }

            for (int i = 0; i < 4; i++)
            {
                int a = first + 2 + i;
                int b = first + 2 + (i + 1) % 4;
                triangles.AddRange(new[] { first, a, b, first + 1, b, a });
            }
        }

        private Mesh TakeMesh(string meshName)
        {
            var mesh = new Mesh { name = meshName };
            meshes.Add(mesh);
            Fill(mesh);
            return mesh;
        }

        /// <summary>Puts what has been added in a mesh and starts again.</summary>
        private void Fill(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            vertices.Clear();
            colors.Clear();
            triangles.Clear();
        }

        private GameObject CreateObject(string objectName, Material glow, Mesh mesh)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = glow;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }
    }
}
