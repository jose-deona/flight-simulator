using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FlightSimulator.City
{
    /// <summary>
    /// Everything under and around the buildings: the streets, the blocks, the trees, the
    /// <see cref="Countryside"/> and the <see cref="Runway"/>. Made by the CityGenerator, which adds the blocks one by one with
    /// <see cref="AddBlock"/> and then calls <see cref="Build"/>.
    /// The ground is solid, hills included. It is drawn in three pieces, one inside the other: the streets, the
    /// fields near the city and, with less detail, the land up to the horizon.
    /// </summary>
    public sealed class CityGround
    {
        /// <summary>Metres from the centre to the edge of the fields and of the land.</summary>
        private const float FieldsHalfSize = 2600f;
        private const float LandHalfSize = 11000f;

        private const int FieldsTextureSize = 1024;
        private const int LandTextureSize = 640;

        /// <summary>Metres covered by one repetition of the grain of the land.</summary>
        private const float GrainSize = 70f;

        private const float PavementTileSize = 15f;
        private const float StreetTreeSpacing = 10f;
        private const int TreesPerPark = 60;
        private const int MaxWoodTrees = 7000;
        private const int WoodTreeTries = 26000;

        private readonly Transform parent;
        private readonly System.Random random;
        private readonly float blockSize;
        private readonly float streetWidth;
        private readonly Countryside countryside;
        private readonly TreeField cityTrees;
        private readonly TreeField woodTrees;
        private readonly Material pavement;
        private readonly Material park;
        private readonly List<Object> assets = new List<Object>();
        private Material streets;

        /// <param name="random">For the looks only, apart from the one that lays out the buildings.</param>
        public CityGround(Transform parent, System.Random random, float blockSize, float streetWidth, Material sidewalkMaterial, Material parkMaterial)
        {
            this.parent = parent;
            this.random = random;
            this.blockSize = blockSize;
            this.streetWidth = streetWidth;
            countryside = new Countryside(random);
            cityTrees = new TreeField(random);
            woodTrees = new TreeField(random);
            pavement = Copy(sidewalkMaterial, GroundTextures.Pavement(random));
            pavement.mainTextureScale = Vector2.one * (blockSize / PavementTileSize);
            park = Copy(parkMaterial, GroundTextures.Park(random));
        }

        /// <summary>A block: pavement for the buildings, with trees along the kerb, or a park.</summary>
        /// <param name="centre">From the centre of the city, at street level.</param>
        public void AddBlock(Transform blocks, Vector3 centre, float height, bool isPark)
        {
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "Block";
            slab.transform.SetParent(blocks, false);
            slab.transform.localPosition = centre + Vector3.up * height / 2f;
            slab.transform.localScale = new Vector3(blockSize, height, blockSize);
            slab.GetComponent<MeshRenderer>().sharedMaterial = isPark ? park : pavement;

            Vector3 top = centre + Vector3.up * height;
            if (isPark)
            {
                PlantPark(top);
            }
            else
            {
                PlantKerb(top);
            }
        }

        /// <summary>Makes the ground and the trees, once every block is in.</summary>
        /// <param name="citySize">Side of the square of blocks, in metres.</param>
        /// <param name="streetMaterial">Needs emission, for the street lamps, and a metallic map.</param>
        /// <param name="landMaterial">Needs a detail map, for the grain.</param>
        /// <param name="glowMaterial">For the lights of the runway. Without it there are none.</param>
        public void Build(float citySize, Material streetMaterial, Material landMaterial, Material leavesMaterial, Material glowMaterial)
        {
            float cityHalf = citySize / 2f + streetWidth;
            CreateStreets(cityHalf, citySize, streetMaterial);

            Texture2D grain = Grain();
            CreateLand("Fields", FieldsHalfSize, cityHalf, 480f, FieldsTextureSize, landMaterial, grain, null, Runway.Area);
            CreateLand("Land", LandHalfSize, FieldsHalfSize, 140f, LandTextureSize, landMaterial, grain, countryside.HeightAt);

            // Copied from the streets of this city, which already have the map of a surface without metal.
            Runway.Create(parent, random, streets, glowMaterial, assets);

            PlantWoods(cityHalf);
            Material leaves = Copy(leavesMaterial, GroundTextures.Leaves(random));
            cityTrees.Build(parent, leaves, castShadows: true);
            woodTrees.Build(parent, leaves, castShadows: false);
        }

        /// <summary>How much the street lamps light: 1 at night, close to 0 in full daylight. Only after <see cref="Build"/>.</summary>
        public void SetLampLight(float light)
        {
            streets.SetColor("_EmissionColor", Color.white * light);
        }

        /// <summary>Frees the meshes, the textures and the materials, which are not freed with the objects.</summary>
        public void Destroy()
        {
            cityTrees.Destroy();
            woodTrees.Destroy();
            foreach (Object asset in assets)
            {
                Object.Destroy(asset);
            }

            assets.Clear();
        }

        private void CreateStreets(float cityHalf, float citySize, Material streetMaterial)
        {
            // The texture goes from the middle of a street to the middle of a block and then comes back.
            float reach = (blockSize + streetWidth) / 2f;
            float firstStreet = -(citySize + streetWidth) / 2f;
            Mesh mesh = LandMesh.Build("Streets", cityHalf, 0f, 240f, (x, z) => new Vector2(x - firstStreet, z - firstStreet) / reach);
            streets = Copy(streetMaterial, GroundTextures.Streets(random, reach, streetWidth / 2f));
            Texture2D lights = GroundTextures.StreetLights(reach, streetWidth / 2f);
            assets.Add(lights);
            streets.SetTexture("_EmissionMap", lights);

            // The street material has the same effects on as the facades, so that they share a shader: a browser
            // takes over a second to prepare each one. This is the map of a surface without any metal.
            Texture2D noMetal = GroundTextures.Create("No Metal", new[] { new Color32(0, 0, 0, 255) }, 1, TextureWrapMode.Repeat, linear: true);
            assets.Add(noMetal);
            streets.SetTexture("_MetallicGlossMap", noMetal);
            CreateGround(mesh, streets);
        }

        private void CreateLand(string name, float halfSize, float halfHole, float spacing, int textureSize, Material material,
                                Texture2D grain, System.Func<float, float, float> heightAt, Rect? gap = null)
        {
            var pixels = new Color32[textureSize * textureSize];
            float metresPerPixel = 2f * halfSize / textureSize;
            for (int row = 0; row < textureSize; row++)
            {
                float z = (row + 0.5f) * metresPerPixel - halfSize;
                for (int column = 0; column < textureSize; column++)
                {
                    float x = (column + 0.5f) * metresPerPixel - halfSize;

                    // Nothing is drawn in the hole.
                    bool isInHole = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < halfHole - 4f * metresPerPixel;
                    if (!isInHole)
                    {
                        Color color = countryside.ColorAt(x, z);
                        color.a = 1f;
                        pixels[row * textureSize + column] = color;
                    }
                }
            }

            Material copy = Copy(material, GroundTextures.Create(name, pixels, textureSize, TextureWrapMode.Clamp));
            copy.SetTexture("_DetailAlbedoMap", grain);
            copy.SetTextureScale("_DetailAlbedoMap", Vector2.one * Mathf.Round(2f * halfSize / GrainSize));

            Vector2 UvAt(float x, float z) => new Vector2(x + halfSize, z + halfSize) / (2f * halfSize);
            Mesh solid = LandMesh.Build(name, halfSize, halfHole, spacing, UvAt, heightAt);
            Mesh visible = gap.HasValue ? LandMesh.Build(name, halfSize, halfHole, spacing, UvAt, heightAt, gap) : solid;
            CreateGround(visible, copy, solid);
        }

        /// <param name="solid">What planes and rubble hit, when it is not the same as what is drawn.</param>
        private void CreateGround(Mesh mesh, Material material, Mesh solid = null)
        {
            assets.Add(mesh);
            if (solid == null)
            {
                solid = mesh;
            }
            else if (solid != mesh)
            {
                assets.Add(solid);
            }

            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshCollider>().sharedMesh = solid;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>
        /// Grass seen from close: lighter and darker spots that multiply the colour of the land, grey for no
        /// change. They are faint, so that it does not show that they repeat.
        /// </summary>
        private Texture2D Grain()
        {
            const int size = 256;
            var tufts = new TileNoise(random, 48);
            var patches = new TileNoise(random, 9);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float u = (float)(i % size) / size;
                float v = (float)(i / size) / size;
                float grey = 0.5f + 0.26f * (tufts.At(u, v) - 0.5f) + 0.08f * (patches.At(u, v) - 0.5f) + random.Range(-0.05f, 0.05f);
                pixels[i] = new Color(grey, grey, grey, 1f);
            }

            Texture2D texture = GroundTextures.Create("Land Grain", pixels, size, TextureWrapMode.Repeat, linear: true);
            assets.Add(texture);
            return texture;
        }

        private void PlantPark(Vector3 centre)
        {
            for (int i = 0; i < TreesPerPark; i++)
            {
                float u = random.Range(0.04f, 0.96f);
                float v = random.Range(0.04f, 0.96f);
                float radius = random.Range(2.4f, 4.6f);
                if (!GroundTextures.IsParkPath(u, v))
                {
                    cityTrees.Add(centre + new Vector3(u - 0.5f, 0f, v - 0.5f) * blockSize, radius);
                }
            }
        }

        private void PlantKerb(Vector3 centre)
        {
            const float fromKerb = 1.6f;
            float edge = blockSize / 2f - fromKerb;
            for (float along = -edge + StreetTreeSpacing / 2f; along < edge; along += StreetTreeSpacing)
            {
                PlantStreetTree(centre + new Vector3(along, 0f, edge));
                PlantStreetTree(centre + new Vector3(along, 0f, -edge));
                PlantStreetTree(centre + new Vector3(edge, 0f, along));
                PlantStreetTree(centre + new Vector3(-edge, 0f, along));
            }
        }

        /// <summary>One in four is missing, as in a real street.</summary>
        private void PlantStreetTree(Vector3 position)
        {
            float radius = random.Range(1.4f, 2.3f);
            if (random.Chance(0.75f))
            {
                cityTrees.Add(position, radius);
            }
        }

        private void PlantWoods(float cityHalf)
        {
            const float verge = 30f;
            int planted = 0;
            for (int i = 0; i < WoodTreeTries && planted < MaxWoodTrees; i++)
            {
                float x = random.Range(-FieldsHalfSize, FieldsHalfSize);
                float z = random.Range(-FieldsHalfSize, FieldsHalfSize);
                bool isInCity = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < cityHalf + verge;
                if (!isInCity && countryside.IsWood(x, z))
                {
                    woodTrees.Add(new Vector3(x, 0f, z), random.Range(4f, 8f));
                    planted++;
                }
            }
        }

        private Material Copy(Material material, Texture2D texture)
        {
            var copy = new Material(material) { name = $"{material.name} ({texture.name})", color = Color.white, mainTexture = texture };
            assets.Add(texture);
            assets.Add(copy);
            return copy;
        }
    }
}
