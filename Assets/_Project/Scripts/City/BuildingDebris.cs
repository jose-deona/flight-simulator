using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// Breaks a building's volume into a grid of box-shaped chunks with physics,
    /// pushed away from the impact. All chunks hang from one parent object that is
    /// destroyed after <see cref="DebrisSettings.Lifetime"/>, so nothing is left behind.
    /// </summary>
    public static class BuildingDebris
    {
        /// <param name="building">Building that collapsed (its position and size give the debris volume).</param>
        /// <param name="impactPoint">World point where it was hit.</param>
        /// <param name="impactVelocity">Velocity of whatever hit it, in m/s.</param>
        /// <param name="material">Material for the chunks.</param>
        public static GameObject Spawn(Building building, DebrisSettings settings,
                                       Vector3 impactPoint, Vector3 impactVelocity, Material material)
        {
            Vector3 size = building.Size;
            Vector3Int counts = ChunkCounts(size, settings);
            Vector3 chunkSize = new Vector3(size.x / counts.x, size.y / counts.y, size.z / counts.z);
            float chunkMass = chunkSize.x * chunkSize.y * chunkSize.z * settings.Density;

            var root = new GameObject($"Debris ({building.name})");
            root.transform.SetPositionAndRotation(building.transform.position, building.transform.rotation);

            Vector3 centre = building.transform.position + Vector3.up * size.y / 2f;
            for (int x = 0; x < counts.x; x++)
            {
                for (int y = 0; y < counts.y; y++)
                {
                    for (int z = 0; z < counts.z; z++)
                    {
                        // Local position of this chunk's centre; the building's pivot is the centre of its base.
                        Vector3 local = new Vector3(
                            (x + 0.5f) * chunkSize.x - size.x / 2f,
                            (y + 0.5f) * chunkSize.y,
                            (z + 0.5f) * chunkSize.z - size.z / 2f);

                        GameObject chunk = CreateChunk(root.transform, local, chunkSize, chunkMass, material);
                        Vector3 position = chunk.transform.position;

                        // Pushed by the impact (more near the hit point) and spread outwards from the centre.
                        float closeness = 1f / (1f + Vector3.Distance(position, impactPoint) / settings.ChunkSize);
                        Vector3 outwards = (position - centre).normalized * Random.Range(0f, settings.SpreadSpeed);
                        chunk.GetComponent<Rigidbody>().linearVelocity = impactVelocity * settings.ImpactTransfer * closeness + outwards;
                    }
                }
            }

            Object.Destroy(root, settings.Lifetime);
            return root;
        }

        /// <summary>
        /// Chunks along each axis: the building size divided by the chunk size, scaled down
        /// evenly when the total would go over <see cref="DebrisSettings.MaxChunks"/>.
        /// </summary>
        private static Vector3Int ChunkCounts(Vector3 size, DebrisSettings settings)
        {
            Vector3 wanted = size / settings.ChunkSize;
            float total = Mathf.Max(1f, wanted.x) * Mathf.Max(1f, wanted.y) * Mathf.Max(1f, wanted.z);
            float shrink = total > settings.MaxChunks ? Mathf.Pow(settings.MaxChunks / total, 1f / 3f) : 1f;

            return new Vector3Int(
                Mathf.Max(1, Mathf.FloorToInt(wanted.x * shrink)),
                Mathf.Max(1, Mathf.FloorToInt(wanted.y * shrink)),
                Mathf.Max(1, Mathf.FloorToInt(wanted.z * shrink)));
        }

        private static GameObject CreateChunk(Transform parent, Vector3 localPosition, Vector3 size, float mass, Material material)
        {
            GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chunk.name = "Chunk";
            chunk.transform.SetParent(parent, false);
            chunk.transform.localPosition = localPosition;
            chunk.transform.localScale = size;
            chunk.GetComponent<MeshRenderer>().sharedMaterial = material;
            chunk.AddComponent<DebrisChunk>();

            var body = chunk.AddComponent<Rigidbody>();
            body.mass = mass;
            return chunk;
        }
    }
}
