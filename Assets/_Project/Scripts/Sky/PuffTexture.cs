using UnityEngine;

namespace FlightSimulator.Sky
{
    /// <summary>
    /// The puffs every cloud is drawn with, made in code so the project ships no texture. There are
    /// <see cref="Columns"/> x <see cref="Columns"/> different ones in a single texture. Each is a heap of round
    /// lumps, like the top of a cumulus: white where a lump faces the sky, greyer below and between them,
    /// with a frayed edge.
    /// </summary>
    public static class PuffTexture
    {
        /// <summary>Puffs along each side of the texture.</summary>
        public const int Columns = 2;

        private const int Lumps = 26;

        /// <summary>One lump: where it is in its puff, whose sides go from -1 to 1, and its radius.</summary>
        private struct Lump
        {
            public Vector3 Centre;
            public float Radius;
        }

        /// <summary>Creates the texture, with puffs <paramref name="puffSize"/> pixels wide.</summary>
        public static Texture2D Create(int puffSize = 256, int seed = 7)
        {
            int size = puffSize * Columns;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Cloud Puffs",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
            };

            var pixels = new Color32[size * size];
            for (int puff = 0; puff < Columns * Columns; puff++)
            {
                int left = puff % Columns * puffSize;
                int bottom = puff / Columns * puffSize;
                Draw(pixels, size, left, bottom, puffSize, seed + puff * 101);
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static void Draw(Color32[] pixels, int size, int left, int bottom, int puffSize, int seed)
        {
            Lump[] lumps = MakeLumps(new System.Random(seed));
            for (int y = 0; y < puffSize; y++)
            {
                for (int x = 0; x < puffSize; x++)
                {
                    float u = (x + 0.5f) / puffSize;
                    float v = (y + 0.5f) / puffSize;

                    // Pushed around by noise, so that the lumps are not perfect balls.
                    float px = u * 2f - 1f + 0.22f * (Fbm(u * 7f, v * 7f, seed) - 0.5f);
                    float py = v * 2f - 1f + 0.22f * (Fbm(u * 7f, v * 7f, seed + 57) - 0.5f);

                    float grey = Shade(lumps, px, py) + 0.1f * (Fbm(u * 12f, v * 12f, seed + 91) - 0.5f);
                    byte light = (byte)(255f * Mathf.Clamp01(grey));
                    pixels[(bottom + y) * size + left + x] = new Color32(light, light, light, (byte)(255f * Alpha(u, v, seed)));
                }
            }
        }

        private static Lump[] MakeLumps(System.Random random)
        {
            var lumps = new Lump[Lumps];
            for (int i = 0; i < Lumps; i++)
            {
                float angle = (float)random.NextDouble() * 2f * Mathf.PI;
                float distance = 0.75f * Mathf.Sqrt((float)random.NextDouble());
                lumps[i] = new Lump
                {
                    Centre = new Vector3(distance * Mathf.Cos(angle), distance * Mathf.Sin(angle), 0.5f * (1f - distance)),
                    Radius = Mathf.Lerp(0.2f, 0.42f, (float)random.NextDouble()),
                };
            }

            return lumps;
        }

        /// <summary>
        /// Light on the lumps at a point, from about 0.75 to 1. Where lumps meet they blend a little, which rounds
        /// the crease between them.
        /// </summary>
        private static float Shade(Lump[] lumps, float x, float y)
        {
            const float sharpness = 14f;
            float light = 0f;
            float total = 0f;
            foreach (Lump lump in lumps)
            {
                float dx = x - lump.Centre.x;
                float dy = y - lump.Centre.y;
                float inside = 1f - (dx * dx + dy * dy) / (lump.Radius * lump.Radius);
                if (inside <= 0f)
                {
                    continue;
                }

                // From 0 at the rim of the lump, so that it comes in without a line.
                float height = Mathf.Sqrt(inside);
                float weight = inside * Mathf.Exp(sharpness * (lump.Centre.z + height * lump.Radius));
                float upwards = dy / lump.Radius;
                light += weight * (0.88f + 0.14f * upwards + 0.05f * height);
                total += weight;
            }

            const float behind = 0.86f;
            return (light + behind) / (total + 1f);
        }

        /// <summary>
        /// Opacity at (<paramref name="u"/>, <paramref name="v"/>), both 0 to 1: 0 at and beyond
        /// the rim, close to 1 in the middle, with a frayed edge.
        /// </summary>
        public static float Alpha(float u, float v, int seed)
        {
            float dx = u * 2f - 1f;
            float dy = v * 2f - 1f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float lumps = Fbm(u * 5f, v * 5f, seed) - 0.5f;
            float edge = Mathf.Clamp01((1f - r * (1f + 1.1f * lumps)) / 0.55f);
            float soft = edge * edge * (3f - 2f * edge);

            // Whatever the lumps do, nothing is left at the rim of the square.
            return soft * Mathf.Clamp01((1f - r) * 2.5f);
        }

        /// <summary>Four octaves of value noise, 0 to 1.</summary>
        private static float Fbm(float x, float y, int seed)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            for (int octave = 0; octave < 4; octave++)
            {
                sum += amplitude * ValueNoise(x, y, seed + octave * 31);
                x *= 2f;
                y *= 2f;
                amplitude *= 0.5f;
            }

            return sum / 0.9375f;
        }

        private static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float fx = x - xi;
            float fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);

            float a = Hash(xi, yi, seed);
            float b = Hash(xi + 1, yi, seed);
            float c = Hash(xi, yi + 1, seed);
            float d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144665);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }
    }
}
