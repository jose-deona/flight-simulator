using UnityEngine;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// Builds a simple, stylised fighter cockpit from primitives around the pilot's eye: a
    /// dashboard with the instrument screen, a glare shield over it, side consoles with a side
    /// stick on the right, and the frame of the canopy. Nothing has a collider, so the cockpit
    /// never touches the plane's physics, hits or crashes, and nothing casts shadows.
    ///
    /// Positions are in the plane's axes (x right, y up, z forward), around
    /// <see cref="EyePosition"/>, which must match the cockpit camera's follow offset.
    /// </summary>
    public static class CockpitModel
    {
        /// <summary>Where the pilot's eyes are, in the plane's axes. Same as the cockpit camera's offset.</summary>
        public static readonly Vector3 EyePosition = new Vector3(0f, 1.25f, 1.2f);

        /// <summary>
        /// Builds the cockpit under <paramref name="plane"/> and returns its root. The screen gets
        /// <paramref name="screenMaterial"/>; everything else <paramref name="frameMaterial"/>.
        /// </summary>
        public static GameObject Build(Transform plane, Material frameMaterial, Material screenMaterial)
        {
            var root = new GameObject("Cockpit");
            root.transform.SetParent(plane, false);
            Transform parent = root.transform;

            // Dashboard in front, low enough to leave the view ahead open, with the screen on its face.
            Box(parent, "Dashboard", new Vector3(0f, 0.9f, 2.15f), new Vector3(1.3f, 0.36f, 0.12f), frameMaterial);
            Box(parent, "Glare Shield", new Vector3(0f, 1.1f, 2.02f), new Vector3(1.3f, 0.04f, 0.3f), frameMaterial);
            InstrumentScreen(parent, new Vector3(0f, 0.92f, 2.085f), new Vector2(1.16f, 0.29f), screenMaterial);

            // Side consoles along the seat, and the side stick on the right one.
            Box(parent, "Left Console", new Vector3(-0.5f, 0.88f, 1.35f), new Vector3(0.3f, 0.26f, 1.3f), frameMaterial);
            Box(parent, "Right Console", new Vector3(0.5f, 0.88f, 1.35f), new Vector3(0.3f, 0.26f, 1.3f), frameMaterial);
            Bar(parent, "Stick", new Vector3(0.42f, 1.01f, 1.75f), new Vector3(0.42f, 1.17f, 1.79f), 0.035f, frameMaterial);
            Box(parent, "Stick Grip", new Vector3(0.42f, 1.2f, 1.8f), new Vector3(0.05f, 0.08f, 0.06f), frameMaterial);

            // Canopy frame: sills along the sides, the windscreen posts and bow, a spine and the rear arch.
            Bar(parent, "Left Sill", new Vector3(-0.72f, 1.05f, 2.1f), new Vector3(-0.72f, 1.05f, 0.3f), 0.06f, frameMaterial);
            Bar(parent, "Right Sill", new Vector3(0.72f, 1.05f, 2.1f), new Vector3(0.72f, 1.05f, 0.3f), 0.06f, frameMaterial);
            Bar(parent, "Left Post", new Vector3(-0.65f, 1.08f, 2.1f), new Vector3(-0.4f, 1.65f, 1.55f), 0.05f, frameMaterial);
            Bar(parent, "Right Post", new Vector3(0.65f, 1.08f, 2.1f), new Vector3(0.4f, 1.65f, 1.55f), 0.05f, frameMaterial);
            Bar(parent, "Windscreen Bow", new Vector3(-0.4f, 1.65f, 1.55f), new Vector3(0.4f, 1.65f, 1.55f), 0.05f, frameMaterial);
            Bar(parent, "Spine", new Vector3(0f, 1.65f, 1.55f), new Vector3(0f, 1.75f, 0.5f), 0.04f, frameMaterial);
            Bar(parent, "Left Arch", new Vector3(-0.72f, 1.05f, 0.5f), new Vector3(0f, 1.75f, 0.5f), 0.05f, frameMaterial);
            Bar(parent, "Right Arch", new Vector3(0.72f, 1.05f, 0.5f), new Vector3(0f, 1.75f, 0.5f), 0.05f, frameMaterial);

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
