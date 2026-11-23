using UnityEngine;

namespace FlightSimulator.AI
{
    /// <summary>
    /// Builds the fixed part of a training arena from primitives: the ground, a few blocks the
    /// agent has to learn not to fly into, and the circuit the drones follow. Much lighter than
    /// the generated city, so many arenas can train side by side.
    /// Everything is created under the arena, in its local space.
    /// </summary>
    public static class ArenaLayout
    {
        /// <summary>A flat ground square of side 2 x <paramref name="halfSize"/>, with a collider so crashes happen.</summary>
        public static void BuildGround(Transform arena, float halfSize, Material material)
        {
            // Unity's plane is 10 x 10 units.
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(arena, false);
            ground.transform.localScale = new Vector3(halfSize * 0.2f, 1f, halfSize * 0.2f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>
        /// <paramref name="count"/> blocks of random size and height scattered inside
        /// <paramref name="halfSize"/>, kept away from the centre so the circuit stays clear.
        /// </summary>
        public static void BuildObstacles(Transform arena, int count, float halfSize, Vector2 heightRange, Material material, System.Random random)
        {
            var holder = new GameObject("Obstacles").transform;
            holder.SetParent(arena, false);

            for (int i = 0; i < count; i++)
            {
                float width = Mathf.Lerp(30f, 90f, (float)random.NextDouble());
                float depth = Mathf.Lerp(30f, 90f, (float)random.NextDouble());
                float height = Mathf.Lerp(heightRange.x, heightRange.y, (float)random.NextDouble());

                // A random direction and a distance between 20 % and 85 % of the half size.
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = Mathf.Lerp(0.2f, 0.85f, (float)random.NextDouble()) * halfSize;

                GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = $"Block {i + 1}";
                block.transform.SetParent(holder, false);
                block.transform.localPosition = new Vector3(Mathf.Cos(angle) * distance, height * 0.5f, Mathf.Sin(angle) * distance);
                block.transform.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 90f, 0f);
                block.transform.localScale = new Vector3(width, height, depth);
                block.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }

        /// <summary>An empty circuit with <paramref name="waypoints"/> points, placed later with <see cref="PlaceCircuit"/>.</summary>
        public static WaypointCircuit BuildCircuit(Transform arena, int waypoints)
        {
            // Created inactive with its points, so the circuit never exists without them.
            var go = new GameObject("Drone Circuit");
            go.SetActive(false);
            go.transform.SetParent(arena, false);
            for (int i = 0; i < waypoints; i++)
            {
                new GameObject($"Waypoint {i + 1}").transform.SetParent(go.transform, false);
            }

            WaypointCircuit circuit = go.AddComponent<WaypointCircuit>();
            go.SetActive(true);
            return circuit;
        }

        /// <summary>Puts the circuit's points on a circle of <paramref name="radius"/>, alternating between two heights.</summary>
        public static void PlaceCircuit(WaypointCircuit circuit, float radius, Vector2 altitudeRange)
        {
            Transform points = circuit.transform;
            int count = points.childCount;
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                float altitude = i % 2 == 0 ? altitudeRange.x : altitudeRange.y;
                points.GetChild(i).localPosition = new Vector3(Mathf.Cos(angle) * radius, altitude, Mathf.Sin(angle) * radius);
            }
        }
    }
}
