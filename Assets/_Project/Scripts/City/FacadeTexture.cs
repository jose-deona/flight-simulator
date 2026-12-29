using UnityEngine;

namespace FlightSimulator.City
{
    /// <summary>
    /// The walls of one kind of building, drawn from code when the city is generated, as its
    /// <see cref="BuildingTemplate"/> says: colours, size of the windows, brick and balconies.
    /// One tile holds <see cref="BaysPerTile"/> x <see cref="BaysPerTile"/> windows
    /// (columns x floors) and repeats over the walls.
    /// There are four textures of the same size: the colour, how metallic and smooth each point is (so
    /// that only the glass reflects), the relief, and the light of the windows that are lit.
    /// </summary>
    public sealed class FacadeTexture
    {
        /// <summary>Window columns and floors in one repetition of the texture.</summary>
        public const int BaysPerTile = 8;

        private const int PixelsPerBay = 64;
        private const int Size = BaysPerTile * PixelsPerBay;

        // Parts of a bay, as fractions of its side.
        private const float FrameWidth = 0.03f;
        private const float FloorLine = 0.04f;
        private const float BalconyLeft = 0.14f;
        private const float BalconyRight = 0.86f;
        private const float BalconyTop = 0.34f;

        private const float BlindsChance = 0.35f;
        private const int BrickCoursesPerFloor = 16;
        private const int BricksPerBay = 8;

        /// <summary>Height of each part, for the relief. The glass is at 0.</summary>
        private const float WallHeight = 0.8f;
        private const float FrameHeight = 0.5f;
        private const float BalconyHeight = 1.1f;
        private const float ReliefStrength = 1.1f;

        private static readonly Color FrameColor = new Color(0.2f, 0.21f, 0.22f);
        private static readonly Color BlindsColor = new Color(0.62f, 0.59f, 0.53f);
        private static readonly Color MortarColor = new Color(0.55f, 0.52f, 0.48f);
        private static readonly Color BalconyFloorColor = new Color(0.6f, 0.58f, 0.55f);
        private static readonly Color RailColor = new Color(0.16f, 0.16f, 0.17f);
        private static readonly Color WarmLight = new Color(1f, 0.74f, 0.42f);
        private static readonly Color CoolLight = new Color(0.75f, 0.87f, 1f);

        private readonly BuildingTemplate template;
        private readonly TileNoise stains;
        private readonly TileNoise grain;
        private readonly Color32[] albedo = new Color32[Size * Size];
        private readonly Color32[] metallicSmoothness = new Color32[Size * Size];
        private readonly Color32[] emission = new Color32[Size * Size];
        private readonly float[] heights = new float[Size * Size];

        public Texture2D Albedo { get; }

        /// <summary>How metallic (red) and how smooth (alpha) each point is, as the Lit shader reads it.</summary>
        public Texture2D MetallicSmoothness { get; }

        public Texture2D Normal { get; }
        public Texture2D Emission { get; }

        /// <param name="litWindowFraction">Fraction of windows with the light on, from 0 to 1.</param>
        public FacadeTexture(System.Random random, BuildingTemplate template, float litWindowFraction)
        {
            this.template = template;
            stains = new TileNoise(random, 12);
            grain = new TileNoise(random, 170);

            for (int bayX = 0; bayX < BaysPerTile; bayX++)
            {
                for (int bayY = 0; bayY < BaysPerTile; bayY++)
                {
                    DrawBay(bayX, bayY, RandomWindow(random, litWindowFraction));
                }
            }

            Albedo = CreateTexture("Facade Albedo", albedo, linear: false);
            MetallicSmoothness = CreateTexture("Facade Metallic Smoothness", metallicSmoothness, linear: true);
            Normal = CreateTexture("Facade Normal", Relief(), linear: true);
            Emission = CreateTexture("Facade Emission", emission, linear: false);
        }

        /// <summary>Frees the textures. Textures created from code are not freed automatically.</summary>
        public void Destroy()
        {
            Object.Destroy(Albedo);
            Object.Destroy(MetallicSmoothness);
            Object.Destroy(Normal);
            Object.Destroy(Emission);
        }

        /// <summary>What makes one window different from the next one.</summary>
        private struct Window
        {
            public float Tint;

            /// <summary>How far down the blinds are: 0 open, 1 closed.</summary>
            public float Blinds;

            /// <summary>Black with the light off.</summary>
            public Color Light;
        }

        private static Window RandomWindow(System.Random random, float litWindowFraction)
        {
            var window = new Window
            {
                Tint = random.Range(0.75f, 1.15f),
                Blinds = random.Chance(BlindsChance) ? random.Range(0.15f, 0.8f) : 0f,
                Light = Color.black,
            };

            if (random.Chance(litWindowFraction))
            {
                window.Light = (random.Chance(0.75f) ? WarmLight : CoolLight) * random.Range(0.4f, 1f);
            }

            return window;
        }

        private void DrawBay(int bayX, int bayY, Window window)
        {
            Vector2 size = template.WindowSize;
            float left = (1f - size.x) / 2f;
            float right = 1f - left;
            float bottom = template.WindowSill;
            float top = Mathf.Min(bottom + size.y, 1f);
            bool hasBalcony = template.HasBalconies && bayX % 4 < 2;

            for (int y = 0; y < PixelsPerBay; y++)
            {
                float v = (y + 0.5f) / PixelsPerBay;
                for (int x = 0; x < PixelsPerBay; x++)
                {
                    float u = (x + 0.5f) / PixelsPerBay;
                    int index = (bayY * PixelsPerBay + y) * Size + bayX * PixelsPerBay + x;
                    bool isWindow = u > left && u < right && v > bottom && v < top;

                    emission[index] = Color.black;
                    if (isWindow && IsFrame(u, v, left, right, bottom, top))
                    {
                        Paint(index, FrameColor, 0.6f, 0.5f, FrameHeight);
                    }
                    else if (isWindow)
                    {
                        DrawGlass(index, window, (v - bottom) / (top - bottom));
                    }
                    else
                    {
                        DrawWall(index, u, v);
                    }

                    if (hasBalcony && u > BalconyLeft && u < BalconyRight && v > FloorLine && v < BalconyTop)
                    {
                        DrawBalcony(index, u, v);
                    }
                }
            }
        }

        /// <summary>The edge of the window and the bar down its middle.</summary>
        private static bool IsFrame(float u, float v, float left, float right, float bottom, float top)
        {
            return u - left < FrameWidth || right - u < FrameWidth || v - bottom < FrameWidth || top - v < FrameWidth
                || Mathf.Abs(u - 0.5f) < FrameWidth / 2f;
        }

        /// <param name="height">Height in the window: 0 at its bottom, 1 at its top.</param>
        private void DrawGlass(int index, Window window, float height)
        {
            // The top is a little darker, in the shade of the wall.
            Color color = template.GlassColor * (window.Tint * Mathf.Lerp(1f, 0.7f, (height - 0.85f) / 0.15f));
            if (height > 1f - window.Blinds)
            {
                color = Color.Lerp(color, BlindsColor, 0.45f);
            }

            Paint(index, color, template.GlassReflection, 0.93f, 0f);
            emission[index] = Opaque(window.Light * Mathf.Lerp(0.55f, 1f, height));
        }

        /// <param name="u">Position in the bay, from 0 to 1.</param>
        private void DrawWall(int index, float u, float v)
        {
            float x = (index % Size) / (float)Size;
            float y = (index / Size) / (float)Size;
            float stain = stains.At(x, y);
            float fine = grain.At(x, y);

            Color color = template.WallColor * (Mathf.Lerp(0.78f, 1.12f, stain) * Mathf.Lerp(0.92f, 1.06f, fine));
            if (template.IsBrick && IsMortar(u, v))
            {
                color = Color.Lerp(color, MortarColor, 0.45f);
            }

            bool isFloorLine = v < FloorLine;
            if (isFloorLine)
            {
                color *= 0.72f;
            }

            float height = isFloorLine ? FrameHeight : WallHeight + fine * 0.06f;
            Paint(index, color, 0f, template.WallSmoothness * Mathf.Lerp(0.7f, 1.2f, stain), height);
        }

        private static bool IsMortar(float u, float v)
        {
            float course = v * BrickCoursesPerFloor;
            float shift = (int)course % 2 == 0 ? 0f : 0.5f;
            return Mathf.Repeat(course, 1f) < 0.25f || Mathf.Repeat(u * BricksPerBay + shift, 1f) < 0.12f;
        }

        /// <summary>The slab and the bars of a balcony, and what is behind them in its shade.</summary>
        private void DrawBalcony(int index, float u, float v)
        {
            bool isSlab = v < FloorLine + 0.05f;
            bool isRail = v > BalconyTop - 0.04f || Mathf.Repeat(u * 16f, 1f) < 0.3f;
            if (isSlab || isRail)
            {
                Paint(index, isSlab ? BalconyFloorColor : RailColor, 0f, 0.3f, BalconyHeight);
                emission[index] = Color.black;
            }
            else
            {
                albedo[index] = Opaque((Color)albedo[index] * 0.62f);
            }
        }

        private void Paint(int index, Color color, float metallic, float smoothness, float height)
        {
            albedo[index] = Opaque(color);
            metallicSmoothness[index] = new Color(metallic, metallic, metallic, smoothness);
            heights[index] = height;
        }

        private static Color Opaque(Color color)
        {
            color.a = 1f;
            return color;
        }

        /// <summary>The normal map, from how the height changes between neighbouring pixels.</summary>
        private Color32[] Relief()
        {
            var normals = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                int above = (y + 1) % Size * Size;
                int below = (y + Size - 1) % Size * Size;
                for (int x = 0; x < Size; x++)
                {
                    float slopeX = heights[y * Size + (x + 1) % Size] - heights[y * Size + (x + Size - 1) % Size];
                    float slopeY = heights[above + x] - heights[below + x];
                    Vector3 normal = new Vector3(-slopeX * ReliefStrength, -slopeY * ReliefStrength, 1f).normalized;
                    normals[y * Size + x] = new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f, 1f);
                }
            }

            return normals;
        }

        private static Texture2D CreateTexture(string name, Color32[] pixels, bool linear)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, mipChain: true, linear)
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
