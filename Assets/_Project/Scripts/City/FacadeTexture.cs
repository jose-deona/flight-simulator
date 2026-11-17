using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// Window pattern for the building walls, drawn from code when the city is generated.
    /// One tile holds <see cref="BaysPerTile"/> x <see cref="BaysPerTile"/> windows
    /// (columns x floors) and repeats over the walls.
    /// <see cref="Albedo"/> is white wall with dark glass, so each template's colour
    /// tints it; <see cref="Emission"/> lights up a random part of the windows.
    /// </summary>
    public sealed class FacadeTexture
    {
        /// <summary>Window columns and floors in one repetition of the texture.</summary>
        public const int BaysPerTile = 8;

        private const int PixelsPerBay = 32;

        // Window rectangle inside a bay, in pixels: the rest is wall.
        private const int WindowLeft = 6;
        private const int WindowRight = 26;
        private const int WindowBottom = 8;
        private const int WindowTop = 27;

        private static readonly Color32 WallColor = new Color32(235, 235, 235, 255);
        private static readonly Color32 FloorLineColor = new Color32(190, 190, 190, 255);
        private static readonly Color32 GlassColor = new Color32(45, 55, 70, 255);
        private static readonly Color32 Dark = new Color32(0, 0, 0, 255);
        private static readonly Color32 WarmLight = new Color32(255, 210, 140, 255);
        private static readonly Color32 CoolLight = new Color32(200, 225, 255, 255);

        public Texture2D Albedo { get; }
        public Texture2D Emission { get; }

        /// <param name="litWindowFraction">Fraction of windows with the light on, from 0 to 1.</param>
        public FacadeTexture(System.Random random, float litWindowFraction)
        {
            int size = BaysPerTile * PixelsPerBay;
            var albedo = new Color32[size * size];
            var emission = new Color32[size * size];

            for (int bayX = 0; bayX < BaysPerTile; bayX++)
            {
                for (int bayY = 0; bayY < BaysPerTile; bayY++)
                {
                    Color32 light = Dark;
                    if (random.Chance(litWindowFraction))
                    {
                        light = random.Chance(0.75f) ? WarmLight : CoolLight;
                    }

                    DrawBay(bayX, bayY, light, albedo, emission, size);
                }
            }

            Albedo = CreateTexture("Facade Albedo", albedo, size);
            Emission = CreateTexture("Facade Emission", emission, size);
        }

        /// <summary>Frees both textures. Textures created from code are not freed automatically.</summary>
        public void Destroy()
        {
            Object.Destroy(Albedo);
            Object.Destroy(Emission);
        }

        private static void DrawBay(int bayX, int bayY, Color32 light, Color32[] albedo, Color32[] emission, int size)
        {
            for (int x = 0; x < PixelsPerBay; x++)
            {
                for (int y = 0; y < PixelsPerBay; y++)
                {
                    bool isWindow = x >= WindowLeft && x < WindowRight && y >= WindowBottom && y < WindowTop;
                    bool isFloorLine = y < 2;

                    int index = (bayY * PixelsPerBay + y) * size + bayX * PixelsPerBay + x;
                    albedo[index] = isWindow ? GlassColor : isFloorLine ? FloorLineColor : WallColor;
                    emission[index] = isWindow ? light : Dark;
                }
            }
        }

        private static Texture2D CreateTexture(string name, Color32[] pixels, int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };

            texture.SetPixels32(pixels);

            // Build the mipmaps and drop the CPU copy: the pixels are only needed on the GPU.
            texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return texture;
        }
    }
}
