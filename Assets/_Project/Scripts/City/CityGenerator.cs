using System.Collections.Generic;
using FlightSimulator.Settings;
using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// Builds a city when the scene starts: a square grid of blocks separated by
    /// streets, each block split into lots, and a building from a random template
    /// on each lot. Tall templates are more likely towards the centre (see
    /// <see cref="BuildingTemplate.WeightAt"/>). Some blocks are left as parks.
    /// The same seed always gives the same city. By default every build picks a new seed, so
    /// every match (and every Retry) flies over a different city; the seed used is written to
    /// the console and kept in <see cref="Seed"/> so a city can be built again.
    /// The streets are the same in every city: only the lots, the buildings and the parks change.
    /// The city is centred on this GameObject's position.
    /// </summary>
    public class CityGenerator : MonoBehaviour
    {
        [Header("Layout")]
        [Tooltip("Pick a new seed every time the city is built, so every match has a different city. Turn it off to always build the city of the seed below, for example to test a city again.")]
        [SerializeField] private bool randomSeed = true;

        [Tooltip("Seed used when Random Seed is off. The same seed always gives the same city.")]
        [SerializeField] private int seed = 12345;

        [Tooltip("Number of blocks along each side of the square city.")]
        [SerializeField, Min(1)] private int blocksPerSide = 12;

        [Tooltip("Side of one block, in metres.")]
        [SerializeField, Min(10f)] private float blockSize = 90f;

        [Tooltip("Width of the streets between blocks, in metres.")]
        [SerializeField, Min(0f)] private float streetWidth = 24f;

        [Tooltip("Maximum number of lots along each side of a block.")]
        [SerializeField, Range(1, 4)] private int maxLotsPerBlockSide = 3;

        [Tooltip("Free space around each building inside its lot, in metres.")]
        [SerializeField, Min(0f)] private float lotMargin = 3f;

        [Tooltip("Probability of a block being a park with no buildings.")]
        [SerializeField, Range(0f, 1f)] private float parkChance = 0.08f;

        [Header("Buildings")]
        [SerializeField] private BuildingTemplate[] templates;

        [Tooltip("How buildings break apart when hit. Leave empty to make the whole city indestructible.")]
        [SerializeField] private DebrisSettings debrisSettings;

        [Header("Materials")]
        [Tooltip("Base material for the walls. Each template gets a copy with its own textures.")]
        [SerializeField] private Material facadeMaterial;
        [SerializeField] private Material roofMaterial;
        [SerializeField] private Material groundMaterial;
        [SerializeField] private Material sidewalkMaterial;
        [SerializeField] private Material parkMaterial;

        [Header("Windows")]
        [Tooltip("Fraction of windows with the light on.")]
        [SerializeField, Range(0f, 1f)] private float litWindowFraction = 0.25f;

        [Tooltip("Brightness of the lit windows at night. Above 1 they glow with bloom.")]
        [SerializeField, Min(0f)] private float windowLightIntensity = 1.5f;

        [Header("Ground")]
        [Tooltip("Side of the ground square, in metres. Larger than the city so the horizon is not empty.")]
        [SerializeField, Min(10f)] private float groundSize = 6000f;

        [Tooltip("Height of the pavement blocks above the street, in metres.")]
        [SerializeField, Min(0.01f)] private float sidewalkHeight = 0.2f;

        /// <summary>Blocks along each side of the parts of the city that are drawn together. More of them means fewer things to draw, but fewer out of sight.</summary>
        private const int BlocksPerGroupSide = 3;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private readonly List<Building> buildings = new List<Building>();
        private readonly Dictionary<BuildingTemplate, Material> wallMaterials = new Dictionary<BuildingTemplate, Material>();
        private readonly List<FacadeTexture> facadeTextures = new List<FacadeTexture>();
        private Material gravelMaterial;
        private float windowLight = 1f;

        /// <summary>
        /// Places what is on the roofs and draws the textures. Apart from the one of the layout, so
        /// that a change in how the city looks does not move its buildings.
        /// </summary>
        private System.Random looksRandom;

        private Transform blocksParent;

        /// <summary>Every building of the current city.</summary>
        public IReadOnlyList<Building> Buildings => buildings;

        /// <summary>Seed the current city was built from. Set it in the Inspector, with Random Seed off, to build that city again.</summary>
        public int Seed { get; private set; }

        /// <summary>How much the light of the windows shows: 1 at night, close to 0 in full daylight.</summary>
        public float WindowLight
        {
            get => windowLight;
            set
            {
                windowLight = value;
                foreach (Material material in wallMaterials.Values)
                {
                    material.SetColor(EmissionColorId, Color.white * (windowLightIntensity * windowLight));
                }
            }
        }

        /// <summary>Side of the square covered by blocks and streets, in metres.</summary>
        public float CitySize => blocksPerSide * blockSize + (blocksPerSide - 1) * streetWidth;

        private void Awake()
        {
            Generate();
        }

        private void OnDestroy()
        {
            DestroyGeneratedAssets();
        }

        /// <summary>
        /// Removes the current city, if any, and builds a new one, from a new random seed or from
        /// the seed set in the Inspector (see <see cref="randomSeed"/>), unless <see cref="MatchWorld"/> has one.
        /// </summary>
        public void Generate()
        {
            if (!HasEverythingAssigned())
            {
                return;
            }

            Clear();

            // UnityEngine.Random is seeded differently every time the game starts, so it gives a new
            // seed for each city; the city itself keeps using its own System.Random from that seed.
            // A world picked from outside (MatchWorld) comes first.
            Seed = MatchWorld.SeedFor(WorldPart.City) ?? (randomSeed ? Random.Range(1, int.MaxValue) : seed);
            Debug.Log($"{name}: building the city from seed {Seed}.", this);

            var random = new System.Random(Seed);
            looksRandom = new System.Random(unchecked(Seed + 1));
            CreateMaterials();
            CreateGround();

            blocksParent = new GameObject("Blocks").transform;
            blocksParent.SetParent(transform, false);

            float firstBlockCentre = -CitySize / 2f + blockSize / 2f;
            float blockStep = blockSize + streetWidth;
            var groups = new Dictionary<Vector2Int, BuildingGroup>();
            for (int x = 0; x < blocksPerSide; x++)
            {
                for (int z = 0; z < blocksPerSide; z++)
                {
                    var part = new Vector2Int(x / BlocksPerGroupSide, z / BlocksPerGroupSide);
                    if (!groups.TryGetValue(part, out BuildingGroup group))
                    {
                        group = CreateGroup(part);
                        groups.Add(part, group);
                    }

                    Vector3 centre = new Vector3(firstBlockCentre + x * blockStep, 0f, firstBlockCentre + z * blockStep);
                    CreateBlock(centre, random, group);
                }
            }

            foreach (BuildingGroup group in groups.Values)
            {
                group.Build();
            }
        }

        private bool HasEverythingAssigned()
        {
            bool ok = templates != null && templates.Length > 0 && System.Array.IndexOf(templates, null) < 0
                && facadeMaterial != null && roofMaterial != null && groundMaterial != null
                && sidewalkMaterial != null && parkMaterial != null;

            if (!ok)
            {
                Debug.LogError($"{name}: CityGenerator needs at least one template, no empty template slots and every material assigned.", this);
            }

            return ok;
        }

        /// <summary>Destroys every object created by the last <see cref="Generate"/>.</summary>
        private void Clear()
        {
            buildings.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            DestroyGeneratedAssets();
        }

        private void CreateGround()
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(transform, false);

            // The built-in plane is 10 x 10 metres.
            ground.transform.localScale = new Vector3(groundSize / 10f, 1f, groundSize / 10f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMaterial;
        }

        private void CreateBlock(Vector3 centre, System.Random random, BuildingGroup group)
        {
            bool isPark = random.Chance(parkChance);
            CreateSlab(centre, isPark ? parkMaterial : sidewalkMaterial);

            if (isPark)
            {
                return;
            }

            int lotsX = random.RangeInclusive(1, maxLotsPerBlockSide);
            int lotsZ = random.RangeInclusive(1, maxLotsPerBlockSide);
            Vector2 lotSize = new Vector2(blockSize / lotsX, blockSize / lotsZ);
            Vector2 buildableSize = lotSize - 2f * lotMargin * Vector2.one;

            for (int x = 0; x < lotsX; x++)
            {
                for (int z = 0; z < lotsZ; z++)
                {
                    Vector3 lotCentre = centre + new Vector3(
                        -blockSize / 2f + (x + 0.5f) * lotSize.x,
                        sidewalkHeight,
                        -blockSize / 2f + (z + 0.5f) * lotSize.y);

                    BuildingTemplate template = PickTemplate(ClosenessToCentre(lotCentre), random);
                    if (template != null)
                    {
                        CreateBuilding(template, template.PickSize(random, buildableSize), lotCentre, group);
                    }
                }
            }
        }

        private BuildingGroup CreateGroup(Vector2Int part)
        {
            var go = new GameObject($"Buildings {part.x}-{part.y}");
            go.transform.SetParent(blocksParent, false);
            return go.AddComponent<BuildingGroup>();
        }

        /// <summary>1 at the centre of the city, falling to 0 at the middle of its sides and beyond.</summary>
        private float ClosenessToCentre(Vector3 localPosition)
        {
            float distance = new Vector2(localPosition.x, localPosition.z).magnitude;
            return 1f - Mathf.Clamp01(distance / (CitySize / 2f));
        }

        /// <summary>
        /// Random template where each one's chance is its weight at that point of the city.
        /// Null if every template has weight 0 there (the lot stays empty).
        /// </summary>
        private BuildingTemplate PickTemplate(float closenessToCentre, System.Random random)
        {
            float totalWeight = 0f;
            foreach (BuildingTemplate template in templates)
            {
                totalWeight += template.WeightAt(closenessToCentre);
            }

            if (totalWeight <= 0f)
            {
                return null;
            }

            // Roll a point along the sum of the weights and find whose share it falls in.
            float roll = random.Range(0f, totalWeight);
            foreach (BuildingTemplate template in templates)
            {
                roll -= template.WeightAt(closenessToCentre);
                if (roll < 0f)
                {
                    return template;
                }
            }

            return templates[templates.Length - 1];
        }

        /// <summary>Flat slab covering a whole block: pavement under the buildings, or grass for a park.</summary>
        private void CreateSlab(Vector3 centre, Material material)
        {
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "Block";
            slab.transform.SetParent(blocksParent, false);
            slab.transform.localPosition = centre + Vector3.up * sidewalkHeight / 2f;
            slab.transform.localScale = new Vector3(blockSize, sidewalkHeight, blockSize);
            slab.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void CreateBuilding(BuildingTemplate template, Vector3 size, Vector3 position, BuildingGroup group)
        {
            var go = new GameObject(template.name);

            // Parent to the blocks container, not to the slab: the slab is scaled and would squash the building.
            go.transform.SetParent(blocksParent, false);
            go.transform.localPosition = position;

            Vector2 wallTileSize = new Vector2(template.BayWidth, template.FloorHeight) * FacadeTexture.BaysPerTile;
            var building = go.AddComponent<Building>();
            building.Build(template, size, wallTileSize, wallMaterials[template], gravelMaterial, debrisSettings, group, looksRandom);
            buildings.Add(building);
        }

        /// <summary>
        /// One copy of the facade material per template, with the textures of its walls, and one of the
        /// roof material with gravel.
        /// The facade material must have emission, the metallic map and the normal map enabled, so
        /// builds keep that shader variant.
        /// </summary>
        private void CreateMaterials()
        {
            gravelMaterial = new Material(roofMaterial) { name = $"{roofMaterial.name} (Gravel)" };
            gravelMaterial.mainTexture = RoofTexture.Create(looksRandom);

            foreach (BuildingTemplate template in templates)
            {
                if (wallMaterials.ContainsKey(template))
                {
                    continue;
                }

                var material = new Material(facadeMaterial) { name = $"{facadeMaterial.name} ({template.name})" };
                var textures = new FacadeTexture(looksRandom, template, litWindowFraction);
                material.mainTexture = textures.Albedo;
                material.SetTexture("_MetallicGlossMap", textures.MetallicSmoothness);
                material.SetTexture("_BumpMap", textures.Normal);
                material.SetTexture("_EmissionMap", textures.Emission);
                facadeTextures.Add(textures);
                wallMaterials.Add(template, material);
            }

            WindowLight = windowLight;
        }

        /// <summary>Frees the materials and textures created by <see cref="Generate"/>.</summary>
        private void DestroyGeneratedAssets()
        {
            foreach (Material material in wallMaterials.Values)
            {
                Destroy(material);
            }

            wallMaterials.Clear();

            foreach (FacadeTexture textures in facadeTextures)
            {
                textures.Destroy();
            }

            facadeTextures.Clear();

            if (gravelMaterial != null)
            {
                Destroy(gravelMaterial.mainTexture);
                Destroy(gravelMaterial);
                gravelMaterial = null;
            }
        }
    }
}
