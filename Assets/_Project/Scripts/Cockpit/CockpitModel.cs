using FlightSimulator.Model;
using UnityEngine;

namespace FlightSimulator.Cockpit
{
    /// <summary>
    /// Builds a simple, stylised fighter cockpit from primitives around the pilot's eye, inside
    /// the canopy of the plane model: the tub the pilot sits in, a low dashboard with the instrument
    /// screen and a glare shield over it, the glass of the head-up display above the glare shield,
    /// side consoles with a side stick on the right, the sills of the canopy and the seat. The
    /// canopy glass and its frame belong to the plane model.
    /// Nothing has a collider, so the cockpit never touches the plane's physics, hits or crashes,
    /// and nothing casts shadows.
    ///
    /// Positions are in the plane's axes (x right, y up, z forward), around
    /// <see cref="EyePosition"/>, where <see cref="FlightSimulator.Cameras.CockpitHead"/> puts the cockpit camera.
    /// </summary>
    public static class CockpitModel
    {
        /// <summary>Where the pilot's eyes are, in the plane's axes, with the head still.</summary>
        public static Vector3 EyePosition => PlaneMeshBuilder.EyePosition;

        /// <summary>
        /// Builds the cockpit under <paramref name="plane"/> and returns its root. The screen gets
        /// <paramref name="screenMaterial"/>, the glass of the head-up display <paramref name="glassMaterial"/>
        /// and everything else <paramref name="frameMaterial"/>. <paramref name="hudGlass"/> is that
        /// glass, a quad, which the <see cref="HeadUpDisplay"/> is seen through.
        /// </summary>
        public static GameObject Build(Transform plane, Material frameMaterial, Material screenMaterial, Material glassMaterial, out Transform hudGlass)
        {
            var root = new GameObject("Cockpit");
            root.transform.SetParent(plane, false);
            Transform parent = root.transform;

            // The tub, so the pilot does not see through the fuselage around the seat.
            Box(parent, "Floor", new Vector3(0f, 0.05f, 1.95f), new Vector3(0.8f, 0.04f, 1.9f), frameMaterial);
            Box(parent, "Left Wall", new Vector3(-0.4f, 0.26f, 1.95f), new Vector3(0.03f, 0.44f, 1.9f), frameMaterial);
            Box(parent, "Right Wall", new Vector3(0.4f, 0.26f, 1.95f), new Vector3(0.03f, 0.44f, 1.9f), frameMaterial);
            Box(parent, "Seat", new Vector3(0f, 0.62f, 1.72f), new Vector3(0.5f, 0.9f, 0.12f), frameMaterial);

            // Low, like in a fighter, where the pilot sees mostly sky: the edge of the glare shield is
            // 15 degrees below the line of sight and the screen under it between 16 and 28 degrees, in
            // the lower third of the view. The screen keeps the 4:1 shape of the instruments' texture.
            // Only the cockpit view draws the cockpit, so the dashboard can be wider than the fuselage
            // around it.
            Box(parent, "Dashboard", new Vector3(0f, 0.53f, 3.15f), new Vector3(0.9f, 0.36f, 0.1f), frameMaterial);
            Box(parent, "Glare Shield", new Vector3(0f, 0.7f, 3.06f), new Vector3(0.9f, 0.025f, 0.16f), frameMaterial);
            InstrumentScreen(parent, new Vector3(0f, 0.57f, 3.095f), new Vector2(0.8f, 0.2f), screenMaterial);

            // The well for the pilot's legs under the dashboard, so the top of the fuselage around it
            // does not show where the dashboard used to hide it.
            Box(parent, "Leg Well", new Vector3(0f, 0.5f, 2.55f), new Vector3(0.8f, 0.04f, 1.15f), frameMaterial);

            // The head-up display on the glare shield: a pane of glass leaning back towards the pilot
            // in a thin frame, in the line of sight. From the eye it spans about 17 degrees either
            // side of the nose, from 14 degrees below it to 9 above: a little wider than a real
            // fighter's HUD, so the symbols are big enough to read on a monitor. The symbols are
            // projected on it by the HeadUpDisplay.
            var glassBottom = new Vector3(0f, 0.715f, 2.99f);
            var glassTop = new Vector3(0f, 1.03f, 2.89f);
            const float glassHalfWidth = 0.23f;
            var side = new Vector3(glassHalfWidth, 0f, 0f);
            Bar(parent, "HUD Left Post", glassBottom - side, glassTop - side, 0.012f, frameMaterial);
            Bar(parent, "HUD Right Post", glassBottom + side, glassTop + side, 0.012f, frameMaterial);
            Bar(parent, "HUD Top", glassTop - side, glassTop + side, 0.012f, frameMaterial);
            Vector3 glassSpan = glassTop - glassBottom;
            float lean = -Mathf.Atan2(-glassSpan.z, glassSpan.y) * Mathf.Rad2Deg;
            hudGlass = Pane(parent, "HUD Glass", (glassBottom + glassTop) * 0.5f, new Vector2(glassHalfWidth * 2f, glassSpan.magnitude), lean, glassMaterial);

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

        /// <summary>A quad facing the pilot, leaning back by <paramref name="tilt"/> degrees.</summary>
        private static Transform Pane(Transform parent, string name, Vector3 centre, Vector2 size, float tilt, Material material)
        {
            Transform pane = Primitive(PrimitiveType.Quad, parent, name, material);
            pane.localPosition = centre;
            pane.localRotation = Quaternion.Euler(tilt, 0f, 0f);
            pane.localScale = new Vector3(size.x, size.y, 1f);
            return pane;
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
