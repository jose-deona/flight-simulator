using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// The streets, the pavements, the parks and the leaves of the trees, drawn from code when the city is
    /// generated. The caller owns the textures and has to destroy them.
    /// </summary>
    public static class GroundTextures
    {
        private const int StreetSize = 512;
        private const int StreetLightsSize = 128;
        private const int PavementSize = 256;
        private const int ParkSize = 512;
        private const int LeavesSize = 128;

        private static readonly Color WhitePaint = new Color(0.62f, 0.62f, 0.6f);
        private static readonly Color YellowPaint = new Color(0.62f, 0.46f, 0.12f);
        private static readonly Color LampColor = new Color(0.3f, 0.2f, 0.1f);
        private static readonly Color DarkGrass = new Color(0.1f, 0.16f, 0.05f);
        private static readonly Color LightGrass = new Color(0.22f, 0.27f, 0.1f);
        private static readonly Color Sand = new Color(0.46f, 0.4f, 0.29f);

        /// <summary>
        /// The asphalt from the middle of a street to the middle of a block, both ways. Mirrored over and over
        /// it gives every street and crossing of the city.
        /// </summary>
        /// <param name="reach">Metres the texture covers.</param>
        /// <param name="halfStreet">Metres from the middle of a street to the pavement.</param>
        public static Texture2D Streets(System.Random random, float reach, float halfStreet)
        {
            var stains = new TileNoise(random, 16);
            return Draw("Streets", StreetSize, TextureWrapMode.Mirror, (u, v) =>
            {
                float grey = Mathf.Lerp(0.1f, 0.17f, stains.At(u, v)) + random.Range(-0.012f, 0.012f);
                Color color = new Color(grey, grey, grey * 1.03f);

                float x = u * reach;
                float z = v * reach;
                if (x < halfStreet && z > halfStreet)
                {
                    color = Lane(color, x, z - halfStreet);
                }
                else if (z < halfStreet && x > halfStreet)
                {
                    color = Lane(color, z, x - halfStreet);
                }

                return color;
            });
        }

        /// <summary>The paint and the marks of the tyres on a street.</summary>
        /// <param name="across">Metres from the middle of the street.</param>
        /// <param name="along">Metres from the crossing.</param>
        private static Color Lane(Color asphalt, float across, float along)
        {
            const float laneWidth = 3.6f;
            bool isZebra = along > 1.2f && along < 4.5f && across < 9.6f && Mathf.Repeat(across, 1.2f) < 0.6f;
            bool isLaneLine = Mathf.Abs(across - laneWidth) < 0.1f && Mathf.Repeat(along, 9f) < 3.5f;
            bool isParkingLine = Mathf.Abs(across - 2f * laneWidth) < 0.1f;
            if (isZebra || (along > 5f && (isLaneLine || isParkingLine)))
            {
                return WhitePaint;
            }

            if (along > 5f && across > 0.12f && across < 0.34f)
            {
                return YellowPaint;
            }

            float toTyres = Mathf.Abs(Mathf.Abs(Mathf.Repeat(across, laneWidth) - laneWidth / 2f) - 0.85f);
            return across < 2f * laneWidth && toTyres < 0.35f ? asphalt * 0.86f : asphalt;
        }

        /// <summary>
        /// What the street lamps light, for the same place as <see cref="Streets"/>: a warm pool under each of
        /// the lamps, which stand along the kerb.
        /// </summary>
        public static Texture2D StreetLights(float reach, float halfStreet)
        {
            const float firstLamp = 7f;
            const float lampSpacing = 24f;
            return Draw("Street Lights", StreetLightsSize, TextureWrapMode.Mirror, (u, v) =>
            {
                float x = u * reach;
                float z = v * reach;
                float light = 0f;
                for (float along = halfStreet + firstLamp; along < reach + lampSpacing; along += lampSpacing)
                {
                    light += LampLight(x - halfStreet * 0.6f, z - along) + LampLight(z - halfStreet * 0.6f, x - along);
                }

                return LampColor * Mathf.Min(light, 1f);
            });
        }

        /// <summary>How much a lamp lights the ground, from 0 to 1, at a distance in metres along each axis.</summary>
        private static float LampLight(float x, float z)
        {
            const float lampHeight = 7f;
            float falloff = lampHeight * lampHeight / (lampHeight * lampHeight + x * x + z * z);
            return falloff * falloff;
        }

        /// <summary>Slabs of stone, eight along each side.</summary>
        public static Texture2D Pavement(System.Random random)
        {
            const int slabs = 8;
            var stains = new TileNoise(random, 5);
            return Draw("Pavement", PavementSize, TextureWrapMode.Repeat, (u, v) =>
            {
                float grey = Mathf.Lerp(0.3f, 0.42f, stains.At(u, v)) + random.Range(-0.02f, 0.02f);
                bool isJoint = Mathf.Repeat(u * slabs, 1f) < 0.05f || Mathf.Repeat(v * slabs, 1f) < 0.05f;
                grey *= isJoint ? 0.7f : 1f;
                return new Color(grey, grey * 0.98f, grey * 0.94f);
            });
        }

        /// <summary>A whole park: grass, a round path and four that cross it.</summary>
        public static Texture2D Park(System.Random random)
        {
            var patches = new TileNoise(random, 14);
            return Draw("Park", ParkSize, TextureWrapMode.Repeat, (u, v) =>
            {
                Color grass = Color.Lerp(DarkGrass, LightGrass, patches.At(u, v)) * random.Range(0.85f, 1.15f);
                return IsParkPath(u, v) ? Sand * random.Range(0.9f, 1.05f) : grass;
            });
        }

        /// <summary>If there is a path at a point of a park, whose sides go from 0 to 1.</summary>
        public static bool IsParkPath(float u, float v)
        {
            float x = Mathf.Abs(u - 0.5f);
            float y = Mathf.Abs(v - 0.5f);
            float fromCentre = Mathf.Sqrt(x * x + y * y);
            return Mathf.Abs(fromCentre - 0.25f) < 0.016f
                || fromCentre < 0.05f
                || Mathf.Abs(x - y) < 0.02f;
        }

        /// <summary>Part of the texture of the leaves, from its bottom, that has the bark of the trunks.</summary>
        public const float BarkHeight = 0.125f;

        /// <summary>Leaves of several greens, a different one in each part of the texture, over a strip of bark.</summary>
        public static Texture2D Leaves(System.Random random)
        {
            var greens = new TileNoise(random, 5);
            var clumps = new TileNoise(random, 32);
            var dark = new Color(0.03f, 0.05f, 0.015f);
            var fresh = new Color(0.085f, 0.135f, 0.035f);
            var dry = new Color(0.14f, 0.145f, 0.05f);
            var bark = new Color(0.16f, 0.12f, 0.085f);
            return Draw("Leaves", LeavesSize, TextureWrapMode.Repeat, (u, v) => v < BarkHeight
                ? bark * random.Range(0.8f, 1.1f)
                : Color.Lerp(fresh, dry, greens.At(u, v) * 0.8f) * Mathf.Lerp(0.45f, 1.15f, clumps.At(u, v)) + dark * random.Range(0f, 0.6f));
        }

        private static Texture2D Draw(string name, int size, TextureWrapMode wrapMode, System.Func<float, float, Color> colorAt)
        {
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color color = colorAt((x + 0.5f) / size, (y + 0.5f) / size);
                    color.a = 1f;
                    pixels[y * size + x] = color;
                }
            }

            return Create(name, pixels, size, wrapMode);
        }

        /// <summary>A texture with its mipmaps, kept only on the GPU.</summary>
        /// <param name="linear">For values that are not colours to look at.</param>
        public static Texture2D Create(string name, Color32[] pixels, int size, TextureWrapMode wrapMode, bool linear = false)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true, linear)
            {
                name = name,
                wrapMode = wrapMode,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return texture;
        }
    }
}
