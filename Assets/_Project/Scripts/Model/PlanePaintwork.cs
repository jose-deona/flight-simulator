using System.Collections.Generic;
using FlightSimulator.City;
using UnityEngine;

namespace FlightSimulator.Model
{
    /// <summary>
    /// The skin of the planes, made in code: metal panels with their joints and rivets, and paint worn by the
    /// wind. It multiplies the colour of each plane, so the teams keep theirs. The textures and each painted
    /// material are made once and shared by every plane.
    /// </summary>
    public static class PlanePaintwork
    {
        /// <summary>Metres of skin the textures cover. They repeat beyond that.</summary>
        public const float TileSize = 3f;

        private const int Size = 512;
        private const int SmallestPanel = 44;
        private const int JointWidth = 2;
        private const int RivetSpacing = 10;
        private const int RivetInset = 5;
        private const float JointDepth = 0.7f;
        private const float RivetDepth = 0.45f;

        /// <summary>How much of the look of the skin is bare metal, from 0 to 1.</summary>
        private const float Metal = 0.25f;

        private static readonly Dictionary<Material, Material> Painted = new Dictionary<Material, Material>();
        private static Texture2D colors;
        private static Texture2D bumps;
        private static Texture2D shine;

        /// <summary><paramref name="paint"/> with the panels on it.</summary>
        public static Material On(Material paint)
        {
            if (Painted.TryGetValue(paint, out Material painted) && painted != null)
            {
                return painted;
            }

            if (colors == null || bumps == null || shine == null)
            {
                CreateTextures();
            }

            painted = new Material(paint) { name = $"{paint.name} (Panels)", mainTexture = colors };
            painted.SetTexture("_BumpMap", bumps);
            painted.SetTexture("_MetallicGlossMap", shine);

            // The same effects as the facades of the city, so that they share a shader: a browser takes over a
            // second to prepare each one. The planes do not glow, so their emission stays black.
            painted.EnableKeyword("_NORMALMAP");
            painted.EnableKeyword("_METALLICSPECGLOSSMAP");
            painted.EnableKeyword("_EMISSION");
            Painted[paint] = painted;
            return painted;
        }

        private static void CreateTextures()
        {
            var random = new System.Random(16);
            var shade = new float[Size * Size];
            var depth = new float[Size * Size];
            AddPanels(random, new RectInt(0, 0, Size, Size), shade, depth);

            var grime = new TileNoise(random, 7);
            var streaks = new TileNoise(random, 64);
            var pixels = new Color32[Size * Size];
            var shinePixels = new Color32[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float u = (float)(i % Size) / Size;
                float v = (float)(i / Size) / Size;
                float wear = 0.12f * grime.At(u, v) + 0.1f * Streak(streaks, u, v);
                float grey = shade[i] * (1f - wear) * (1f - 0.5f * depth[i]);
                pixels[i] = new Color(grey, grey, grey, 1f);
                shinePixels[i] = new Color(Metal, 0f, 0f, (1f - 2f * wear) * (1f - 0.5f * depth[i]));
            }

            colors = Create("Plane Panels", pixels, false);
            shine = Create("Plane Shine", shinePixels, true);

            for (int i = 0; i < pixels.Length; i++)
            {
                int x = i % Size;
                int y = i / Size;
                float acrossSlope = depth[y * Size + (x + 1) % Size] - depth[y * Size + (x + Size - 1) % Size];
                float alongSlope = depth[(y + 1) % Size * Size + x] - depth[(y + Size - 1) % Size * Size + x];
                Vector3 normal = new Vector3(acrossSlope, alongSlope, 2f).normalized;
                pixels[i] = new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f, 1f);
            }

            bumps = Create("Plane Bumps", pixels, true);
        }

        /// <summary>Cuts the area in two until the panels are small enough, and draws them.</summary>
        private static void AddPanels(System.Random random, RectInt area, float[] shade, float[] depth)
        {
            bool isWide = area.width > area.height;
            int length = isWide ? area.width : area.height;
            bool isBigEnough = length < 4 * SmallestPanel && random.Chance(0.3f);
            if (length < 2 * SmallestPanel || isBigEnough)
            {
                DrawPanel(area, random.Range(0.86f, 1f), shade, depth);
                return;
            }

            int cut = random.Next(SmallestPanel, length - SmallestPanel + 1);
            RectInt first = area;
            RectInt second = area;
            if (isWide)
            {
                first.width = cut;
                second.xMin = area.xMin + cut;
            }
            else
            {
                first.height = cut;
                second.yMin = area.yMin + cut;
            }

            AddPanels(random, first, shade, depth);
            AddPanels(random, second, shade, depth);
        }

        private static void DrawPanel(RectInt area, float tone, float[] shade, float[] depth)
        {
            foreach (Vector2Int point in area.allPositionsWithin)
            {
                int i = point.y * Size + point.x;
                int fromLeft = point.x - area.xMin;
                int fromBottom = point.y - area.yMin;
                int fromSides = Mathf.Min(fromLeft, area.xMax - 1 - point.x);
                int fromEnds = Mathf.Min(fromBottom, area.yMax - 1 - point.y);
                bool isJoint = fromLeft < JointWidth || fromBottom < JointWidth;
                bool isRivet = (fromSides == RivetInset && fromEnds >= RivetInset && fromBottom % RivetSpacing == RivetInset)
                    || (fromEnds == RivetInset && fromSides >= RivetInset && fromLeft % RivetSpacing == RivetInset);

                shade[i] = tone;
                depth[i] = isJoint ? JointDepth : isRivet ? RivetDepth : 0f;
            }
        }

        /// <summary>Thin lines along the flow of the air, from 0 to 1.</summary>
        private static float Streak(TileNoise noise, float u, float v)
        {
            const int rows = 4;
            int row = (int)(v * rows);
            float next = Mathf.SmoothStep(0f, 1f, v * rows - row);
            return Mathf.Lerp(noise.AtCell(u * 64f, row), noise.AtCell(u * 64f, (row + 1) % rows), next);
        }

        private static Texture2D Create(string name, Color32[] pixels, bool isLinear)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, isLinear)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
