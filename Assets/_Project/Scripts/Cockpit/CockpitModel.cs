using FlightSimulator.Model;
using UnityEngine;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// Builds a simple, stylised fighter cockpit from primitives around the pilot's eye, inside
    /// the canopy of the plane model: the tub the pilot sits in, a dashboard with the instrument
    /// screen and a glare shield over it, side consoles with a side stick on the right, the sills
    /// of the canopy and the seat. The canopy glass and its frame belong to the plane model.
    /// Nothing has a collider, so the cockpit never touches the plane's physics, hits or crashes,
    /// and nothing casts shadows.
    ///
    /// Positions are in the plane's axes (x right, y up, z forward), around
    /// <see cref="EyePosition"/>, which must match the cockpit camera's follow offset.
    /// </summary>
    public static class CockpitModel
    {
        /// <summary>Where the pilot's eyes are, in the plane's axes. Same as the cockpit camera's offset.</summary>
        public static Vector3 EyePosition => PlaneMeshBuilder.EyePosition;

        /// <summary>
        /// Builds the cockpit under <paramref name="plane"/> and returns its root. The screen gets
        /// <paramref name="screenMaterial"/>; everything else <paramref name="frameMaterial"/>.
        /// </summary>
        public static GameObject Build(Transform plane, Material frameMaterial, Material screenMaterial)
        {
            var root = new GameObject("Cockpit");
            root.transform.SetParent(plane, false);
            Transform parent = root.transform;

            // The tub, so the pilot does not see through the fuselage around the seat.
            Box(parent, "Floor", new Vector3(0f, 0.05f, 1.95f), new Vector3(0.8f, 0.04f, 1.9f), frameMaterial);
            Box(parent, "Left Wall", new Vector3(-0.4f, 0.26f, 1.95f), new Vector3(0.03f, 0.44f, 1.9f), frameMaterial);
            Box(parent, "Right Wall", new Vector3(0.4f, 0.26f, 1.95f), new Vector3(0.03f, 0.44f, 1.9f), frameMaterial);
            Box(parent, "Seat", new Vector3(0f, 0.62f, 1.72f), new Vector3(0.5f, 0.9f, 0.12f), frameMaterial);

            // Dashboard 0.85 m ahead of the eye, with the screen on its face between 11 and 23 degrees
            // below the line of sight, inside the camera's view. The screen keeps the 4:1 shape of the
            // instruments' texture. The glare shield sits above it, its edge 8 degrees down, so it
            // does not hide the top of the screen. Only the cockpit view draws the cockpit, so the
            // dashboard can be wider than the fuselage around it.
            Box(parent, "Dashboard", new Vector3(0f, 0.64f, 3.1f), new Vector3(0.9f, 0.36f, 0.1f), frameMaterial);
            Box(parent, "Glare Shield", new Vector3(0f, 0.835f, 3.02f), new Vector3(0.9f, 0.03f, 0.18f), frameMaterial);
            InstrumentScreen(parent, new Vector3(0f, 0.66f, 3.045f), new Vector2(0.8f, 0.2f), screenMaterial);

            // Side consoles along the seat, and the side stick on the right one.
            Box(parent, "Left Console", new Vector3(-0.3f, 0.56f, 2.25f), new Vector3(0.14f, 0.12f, 1.1f), frameMaterial);
            Box(parent, "Right Console", new Vector3(0.3f, 0.56f, 2.25f), new Vector3(0.14f, 0.12f, 1.1f), frameMaterial);
            Bar(parent, "Stick", new Vector3(0.24f, 0.55f, 2.45f), new Vector3(0.24f, 0.68f, 2.47f), 0.03f, frameMaterial);
            Box(parent, "Stick Grip", new Vector3(0.24f, 0.71f, 2.48f), new Vector3(0.045f, 0.07f, 0.05f), frameMaterial);

            // Sills where the canopy sits on the fuselage.
            Bar(parent, "Left Sill", new Vector3(-0.41f, 0.48f, 2.95f), new Vector3(-0.41f, 0.48f, 1.0f), 0.05f, frameMaterial);
            Bar(parent, "Right Sill", new Vector3(0.41f, 0.48f, 2.95f), new Vector3(0.41f, 0.48f, 1.0f), 0.05f, frameMaterial);

            return root;
        }

        private static void Box(Transform parent, string name, Vector3 centre, Vector3 size, Material material)
        {
            Transform box = Primitive(PrimitiveType.Cube, parent, name, material);
            box.localPosition = centre;
            box.localScale = size;
        }

        /// <summary>A square bar from one point to another.</summary>
        private static void Bar(Transform parent, string name, Vector3 from, Vector3 to, float thickness, Material material)
        {
            Transform bar = Primitive(PrimitiveType.Cube, parent, name, material);
            Vector3 along = to - from;
            bar.localPosition = (from + to) * 0.5f;
            bar.localRotation = Quaternion.LookRotation(along);
            bar.localScale = new Vector3(thickness, thickness, along.magnitude);
        }

        /// <summary>The instrument screen, a quad facing the pilot.</summary>
        private static void InstrumentScreen(Transform parent, Vector3 centre, Vector2 size, Material material)
        {
            // A quad is seen from its -Z side, which faces the pilot when it is not rotated.
            Transform screen = Primitive(PrimitiveType.Quad, parent, "Instrument Screen", material);
            screen.localPosition = centre;
            screen.localScale = new Vector3(size.x, size.y, 1f);
        }

        private static Transform Primitive(PrimitiveType type, Transform parent, string name, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;

            // Removed at once, not at the end of the frame, so it never joins the plane's Rigidbody.
            Object.DestroyImmediate(part.GetComponent<Collider>());

            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            part.transform.SetParent(parent, false);
            return part.transform;
        }
    }
}
