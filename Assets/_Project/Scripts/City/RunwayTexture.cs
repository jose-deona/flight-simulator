using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>The asphalt of the <see cref="Runway"/> with its paint, the same as on a real one, drawn from code.</summary>
    public static class RunwayTexture
    {
        private const int Across = 128;
        private const int Along = 4096;

        private static readonly Color Paint = new Color(0.68f, 0.68f, 0.66f);

        /// <summary>The digits of its names, 36 and 18, in rows of three from the top.</summary>
        private const string One = ".#.##..#..#.###";
        private const string Three = "###..####..####";
        private const string Six = "####..####.####";
        private const string Eight = "####.#####.####";

        /// <param name="touchdown">Metres from each end to the marks where a landing should touch down.</param>
        public static Texture2D Create(System.Random random, float width, float length, float touchdown)
        {
            var stains = new TileNoise(random, 32);
            var pixels = new Color32[Across * Along];
            for (int row = 0; row < Along; row++)
            {
                float z = (row + 0.5f) / Along * length;
                bool isSouthHalf = z < length / 2f;

                // Seen by whoever lands on the closest end: metres from it, and to the right of the middle.
                float along = isSouthHalf ? z : length - z;
                for (int column = 0; column < Across; column++)
                {
                    float x = ((column + 0.5f) / Across - 0.5f) * width;
                    float right = isSouthHalf ? x : -x;
                    bool isPainted = IsPainted(right, along, width, touchdown) || IsNumber(right, along, isSouthHalf ? Three : One, isSouthHalf ? Six : Eight);

                    float grey = Mathf.Lerp(0.13f, 0.18f, stains.At(x / 60f + 0.5f, z / 60f)) + random.Range(-0.012f, 0.012f);
                    Color color = isPainted ? Paint * random.Range(0.85f, 1f) : new Color(grey, grey, grey * 1.03f);

                    // The rubber the tyres leave where the planes touch down.
                    float rubber = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Abs(x) - 3f) / 5f) * Mathf.Clamp01(1f - Mathf.Abs(along - touchdown - 40f) / 260f);
                    color *= 1f - 0.5f * rubber;
                    color.a = 1f;
                    pixels[row * Across + column] = color;
                }
            }

            var texture = new Texture2D(Across, Along, TextureFormat.RGBA32, mipChain: true)
            {
                name = "Runway",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 16,
            };
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return texture;
        }

        private static bool IsPainted(float right, float along, float width, float touchdown)
        {
            float side = Mathf.Abs(right);
            bool isEdge = side > width / 2f - 1.6f && side < width / 2f - 0.7f;
            bool isMiddle = side < 0.45f && along > 75f && Mathf.Repeat(along - 75f, 50f) < 30f;
            bool isThreshold = along > 6f && along < 36f && side > 1.8f && side < 19.8f && Mathf.Repeat(side - 1.8f, 3.6f) < 1.8f;
            bool isAimingPoint = Mathf.Abs(along - touchdown) < 23f && side > 9f && side < 15f;
            bool isDistanceMark = side > 9f && side < 15f && Mathf.Repeat(side - 9f, 2.1f) < 1.5f
                && (Mathf.Abs(along - touchdown / 2f) < 11f || Mathf.Abs(along - touchdown * 1.5f) < 11f);
            return isEdge || isMiddle || isThreshold || isAimingPoint || isDistanceMark;
        }

        /// <summary>Two digits side by side, 15 m tall, to be read on the way in.</summary>
        private static bool IsNumber(float right, float along, string left, string rightDigit)
        {
            const float bottom = 48f;
            const float cellWidth = 2f;
            const float cellHeight = 3f;
            int row = 4 - Mathf.FloorToInt((along - bottom) / cellHeight);
            int column = Mathf.FloorToInt((Mathf.Abs(right) - 1f) / cellWidth);
            if (row < 0 || row > 4 || column < 0 || column > 2)
            {
                return false;
            }

            return right < 0f ? left[row * 3 + 2 - column] == '#' : rightDigit[row * 3 + column] == '#';
        }
    }
}
