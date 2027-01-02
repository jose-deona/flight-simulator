using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// What the land around the city is like at each point: how high it is, its colour and where the woods
    /// are. It is flat around the city, where the fighting is, and has hills on the horizon. Around the
    /// <see cref="Runway"/> there is only short grass.
    /// Points are in metres from the centre of the city.
    /// </summary>
    public sealed class Countryside
    {
        /// <summary>Metres from the centre where the hills start, and where they reach their full height.</summary>
        private const float HillsStart = 3700f;
        private const float HillsFull = 8500f;
        private const float MinHillHeight = 60f;
        private const float MaxHillHeight = 900f;

        /// <summary>Height of the hills, in metres, with no more fields or woods.</summary>
        private const float FieldsTop = 200f;

        /// <summary>How dense the trees have to be to call it a wood, from 0 to 1.</summary>
        private const float WoodThreshold = 0.56f;

        private const float FieldLength = 260f;
        private const float FieldWidth = 180f;
        private const float RoadHalfWidth = 6f;

        private static readonly Color Woods = new Color(0.07f, 0.11f, 0.04f);
        private static readonly Color Road = new Color(0.2f, 0.2f, 0.2f);
        private static readonly Color ShortGrass = new Color(0.19f, 0.26f, 0.1f);
        private static readonly Color HillGrass = new Color(0.16f, 0.2f, 0.08f);
        private static readonly Color Rock = new Color(0.33f, 0.31f, 0.26f);
        private static readonly Color[] Fields =
        {
            new Color(0.25f, 0.28f, 0.12f),
            new Color(0.4f, 0.36f, 0.2f),
            new Color(0.17f, 0.24f, 0.09f),
            new Color(0.32f, 0.26f, 0.16f),
            new Color(0.21f, 0.29f, 0.12f),
        };

        private readonly TileNoise noise;
        private readonly int fieldSeed;

        public Countryside(System.Random random)
        {
            noise = new TileNoise(random, 64);
            fieldSeed = random.Next(1000);
        }

        public float HeightAt(float x, float z)
        {
            float distance = Mathf.Sqrt(x * x + z * z);
            if (distance <= HillsStart)
            {
                return 0f;
            }

            float shape = 0.6f * Noise(x, z, 2400f) + 0.28f * Noise(x + 700f, z, 900f) + 0.12f * Noise(x, z + 300f, 330f);
            return Mathf.SmoothStep(0f, 1f, (distance - HillsStart) / (HillsFull - HillsStart))
                * Mathf.Lerp(MinHillHeight, MaxHillHeight, shape * shape * 1.6f);
        }

        public bool IsWood(float x, float z) => WoodAt(x, z) > WoodThreshold && !IsRoad(x, z, 20f) && Runway.ClearingAt(x, z) <= 0f;

        public Color ColorAt(float x, float z)
        {
            if (IsRoad(x, z, 0f))
            {
                return Road;
            }

            float tone = Noise(x, z + 5000f, 150f);
            float height = HeightAt(x, z);
            Color hill = Color.Lerp(HillGrass, Rock, height / 700f + tone - 0.6f);
            if (height >= FieldsTop)
            {
                return hill;
            }

            Color color = FieldAt(x, z) * Mathf.Lerp(0.8f, 1.2f, tone);
            color = Color.Lerp(color, Woods, (WoodAt(x, z) - WoodThreshold) * 14f);
            color = Color.Lerp(color, ShortGrass * Mathf.Lerp(0.9f, 1.1f, tone), Runway.ClearingAt(x, z));
            return Color.Lerp(color, hill, height / FieldsTop);
        }

        /// <summary>The avenues in the middle of the city go on across the fields, until the hills.</summary>
        private static bool IsRoad(float x, float z, float margin)
        {
            float halfWidth = RoadHalfWidth + margin;
            return (Mathf.Abs(x) < halfWidth && Mathf.Abs(z) < HillsStart) || (Mathf.Abs(z) < halfWidth && Mathf.Abs(x) < HillsStart);
        }

        private float WoodAt(float x, float z) => 0.7f * Noise(x + 9000f, z, 520f) + 0.3f * Noise(x, z + 9000f, 130f);

        /// <summary>One colour per field, with a darker hedge around it. The fields are a crooked grid.</summary>
        private Color FieldAt(float x, float z)
        {
            float along = (0.94f * x + 0.34f * z) / FieldLength + Noise(x, z, 800f) * 1.6f;
            float across = (0.94f * z - 0.34f * x) / FieldWidth + Noise(x + 4000f, z, 800f) * 1.6f;
            int column = Mathf.FloorToInt(along);
            int row = Mathf.FloorToInt(across);

            uint hash = unchecked((uint)((column + fieldSeed) * 73856093) ^ (uint)(row * 19349663));
            hash = unchecked((hash ^ (hash >> 13)) * 1274126177u);
            Color color = Fields[(hash >> 8) % (uint)Fields.Length];

            float toEdge = Mathf.Min(Edge(along - column) * FieldLength, Edge(across - row) * FieldWidth);
            return toEdge < 5f ? color * 0.55f : color;
        }

        private static float Edge(float t) => Mathf.Min(t, 1f - t);

        /// <summary>Smooth random value from 0 to 1, that changes every <paramref name="size"/> metres.</summary>
        private float Noise(float x, float z, float size) => noise.AtCell(x / size, z / size);
    }
}
