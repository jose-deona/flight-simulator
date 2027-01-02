using System.Collections.Generic;
using FlightSimulator.Flight;
using UnityEngine;
using UnityEngine.Rendering;

namespace FlightSimulator.City
{
    /// <summary>
    /// The runway in the fields next to the city. It can be used both ways. <see cref="CityGround"/> makes it,
    /// leaves a gap in the fields for it and plants no trees around it.
    /// </summary>
    public sealed class Runway : MonoBehaviour
    {
        /// <summary>Size, in metres.</summary>
        public const float Length = 1600f;
        public const float Width = 45f;

        /// <summary>Metres from the start of the runway to the marks where a landing should touch down.</summary>
        public const float TouchdownDistance = 300f;

        /// <summary>Its middle, in metres east and north of the centre of the city. It runs north and south.</summary>
        private static readonly Vector2 Middle = new Vector2(1000f, -1500f);

        /// <summary>Metres from the start of the runway to where a plane waits to take off.</summary>
        private const float StartDistance = 50f;

        /// <summary>Metres of short grass at the sides and past the ends, and over which the land goes back to normal.</summary>
        private const float SideClearing = 80f;
        private const float EndClearing = 480f;
        private const float ClearingEdge = 40f;

        private const int Pieces = 16;

        private RunwayLights lights;

        /// <summary>The ground it takes up, in metres from the centre of the city.</summary>
        public static Rect Area => new Rect(Middle.x - Width / 2f, Middle.y - Length / 2f, Width, Length);

        /// <summary>Where a plane waits to take off, on the ground and looking along the runway.</summary>
        /// <param name="city">Centre of the city.</param>
        public static Pose StartNextTo(Transform city)
        {
            Vector3 place = new Vector3(Middle.x, 0f, Middle.y - Length / 2f + StartDistance);
            return new Pose(city.TransformPoint(place), city.rotation);
        }

        /// <summary>1 on the short grass of the airfield, where nothing grows, and 0 away from it.</summary>
        public static float ClearingAt(float x, float z)
        {
            float side = Mathf.Abs(x - Middle.x) - Width / 2f - SideClearing;
            float end = Mathf.Abs(z - Middle.y) - Length / 2f - EndClearing;
            return Mathf.Clamp01(1f - Mathf.Max(side, end) / ClearingEdge);
        }

        /// <param name="surface">The material of the streets. Copied, not changed.</param>
        /// <param name="glow">For the lights. Without it there are none.</param>
        /// <param name="assets">Where to add what it creates, which is not freed with the object.</param>
        public static Runway Create(Transform city, System.Random random, Material surface, Material glow, List<Object> assets)
        {
            var go = new GameObject("Runway");
            go.transform.SetParent(city, false);
            go.transform.localPosition = new Vector3(Middle.x, 0f, Middle.y);

            Mesh mesh = BuildMesh();
            Texture2D texture = RunwayTexture.Create(random, Width, Length, TouchdownDistance);
            var material = new Material(surface) { name = "Runway", color = Color.white, mainTexture = texture };
            material.SetTexture("_EmissionMap", null);
            material.SetColor("_EmissionColor", Color.black);
            assets.Add(mesh);
            assets.Add(texture);
            assets.Add(material);

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            var runway = go.AddComponent<Runway>();
            if (glow != null)
            {
                runway.lights = RunwayLights.Create(runway, glow);
            }

            return runway;
        }

        /// <summary>The way to land from where a plane is: on the end of the runway closest to it.</summary>
        public LandingApproach ApproachFrom(Vector3 position)
        {
            bool isPastTheMiddle = transform.InverseTransformPoint(position).z > 0f;
            return Approach(isPastTheMiddle);
        }

        /// <param name="reversed">Landing towards the south instead of towards the north.</param>
        public LandingApproach Approach(bool reversed)
        {
            Vector3 forward = reversed ? -transform.forward : transform.forward;
            return new LandingApproach(transform.position + forward * (TouchdownDistance - Length / 2f), forward);
        }

        /// <summary>If a point of the ground is on the asphalt.</summary>
        public bool Contains(Vector3 position)
        {
            Vector3 local = transform.InverseTransformPoint(position);
            return Mathf.Abs(local.x) <= Width / 2f && Mathf.Abs(local.z) <= Length / 2f;
        }

        /// <summary>Shows the way down to one end of the runway as gates in the air, or hides it.</summary>
        public void ShowWayDown(bool visible, bool reversed = false)
        {
            if (lights != null)
            {
                lights.ShowGates(visible && !reversed, visible && reversed);
            }
        }

        /// <summary>A flat strip, in pieces, so that the light and the haze are right along it.</summary>
        private static Mesh BuildMesh()
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0; i <= Pieces; i++)
            {
                float v = (float)i / Pieces;
                for (int side = 0; side < 2; side++)
                {
                    vertices.Add(new Vector3((side - 0.5f) * Width, 0f, (v - 0.5f) * Length));
                    normals.Add(Vector3.up);
                    tangents.Add(new Vector4(1f, 0f, 0f, -1f));
                    uvs.Add(new Vector2(side, v));
                }

                if (i < Pieces)
                {
                    int first = i * 2;
                    triangles.AddRange(new[] { first, first + 2, first + 3, first, first + 3, first + 1 });
                }
            }

            var mesh = new Mesh { name = "Runway" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}
