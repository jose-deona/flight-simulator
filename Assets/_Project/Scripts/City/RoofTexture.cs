using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>The gravel and the stains of the flat roofs, drawn from code. The material gives the colour.</summary>
    public static class RoofTexture
    {
        private const int Size = 256;

        /// <summary>The caller owns the texture and has to destroy it.</summary>
        public static Texture2D Create(System.Random random)
        {
            var stains = new TileNoise(random, 6);
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float stain = stains.At((float)x / Size, (float)y / Size);
                    float grey = Mathf.Lerp(0.62f, 0.95f, stain) + random.Range(-0.09f, 0.05f);
                    pixels[y * Size + x] = new Color(grey, grey * 0.98f, grey * 0.94f, 1f);
                }
            }

            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "Roof",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return texture;
        }
    }
}
