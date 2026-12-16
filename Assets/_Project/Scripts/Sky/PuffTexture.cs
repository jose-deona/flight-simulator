using UnityEngine;

namespace FlightSimulator.Sky
{
    /// <summary>
    /// The soft, lumpy puff every cloud is drawn with, made in code so the project ships no
    /// texture: a round falloff broken up by noise, white, a little darker towards its bottom.
    /// </summary>
    public static class PuffTexture
    {
        /// <summary>Creates the puff texture, <paramref name="size"/> pixels square.</summary>
        public static Texture2D Create(int size = 256, int seed = 7)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Cloud Puff",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float v = (y + 0.5f) / size;
                    float alpha = Alpha(u, v, seed);
                    float shade = 0.86f + 0.14f * v;
                    byte grey = (byte)(255f * shade);
                    pixels[y * size + x] = new Color32(grey, grey, grey, (byte)(255f * alpha));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>
        /// Opacity at (<paramref name="u"/>, <paramref name="v"/>), both 0 to 1: 0 at and beyond
        /// the rim, close to 1 in the middle, with a lumpy edge.
        /// </summary>
        public static float Alpha(float u, float v, int seed)
        {
            float dx = u * 2f - 1f;
            float dy = v * 2f - 1f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float lumps = Fbm(u * 4f, v * 4f, seed) - 0.5f;
            float edge = Mathf.Clamp01((1f - r * (1f + 0.6f * lumps)) / 0.9f);
            float soft = edge * edge * (3f - 2f * edge);

            // Whatever the lumps do, nothing is left at the rim of the square.
            return soft * Mathf.Clamp01((1f - r) * 1.6f);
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
